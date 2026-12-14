using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;
using OpenTelemetry.Trace;
using Quotes.Tests.Integration.Infrastructure;
using QuotesApi.Dtos;
using QuotesApi.Endpoints;
using QuotesApi.Extensions;

namespace Quotes.Tests.Integration;

// Abstract: Sqlite/ and SqlServer/ subclasses run these same tests on each database.
// Every test sends its own traceparent and filters by that TraceId: ASP.NET Core's and EF's
// ActivitySources are process-wide, so this host's exporter also sees spans from tests running in parallel.
public abstract class TracingTests
{
    protected abstract QuotesApiFactory CreateFactory();

    private const string Email = "ada@test.local";
    private const string Password = "right-pw";
    private const string EfSourceName = "OpenTelemetry.Instrumentation.EntityFrameworkCore";

    [Fact]
    public async Task Get_Quotes_ProducesServerSpanWithNestedEfSpan()
    {
        // Arrange
        var spans = new SpanList();
        await using var factory = CreateFactory();
        await using var traced = WithSpans(factory, spans);
        var traceId = ActivityTraceId.CreateRandom();

        // Act
        var response = await traced.CreateClient().SendAsync(Traced(HttpMethod.Get, "/api/quotes", traceId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var trace = await WaitForTraceAsync(spans, traceId);
        var server = trace.Single(a => a.Kind == ActivityKind.Server);
        var ef = trace.Where(a => a.Source.Name == EfSourceName).ToList();
        ef.Should().NotBeEmpty();
        ef.Should().OnlyContain(a => HasAncestor(a, server, trace));
    }

    [Fact]
    public async Task Refresh_ProducesCustomRotateSpan_WithUserIdTag()
    {
        // Arrange
        var spans = new SpanList();
        await using var factory = CreateFactory();
        await using var traced = WithSpans(factory, spans);
        var user = await factory.CreateUserAsync(Email, Password);   // same database as `traced`
        var client = traced.CreateClient();
        var refreshToken = await LoginForRefreshTokenAsync(client);
        var traceId = ActivityTraceId.CreateRandom();

        // Act
        var response = await client.SendAsync(
            Traced(HttpMethod.Post, "/api/auth/refresh", traceId, JsonContent.Create(new RefreshRequest(refreshToken))));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var trace = await WaitForTraceAsync(spans, traceId);
        var rotate = trace.Single(a => a.Source.Name == TelemetryExtensions.SourceName && a.OperationName == "refresh-token.rotate");
        rotate.GetTagItem("user.id").Should().Be(user.Id.ToString());
        rotate.GetTagItem("rotate.outcome").Should().Be("Success");
        trace.Should().Contain(a => a.Source.Name == EfSourceName && HasAncestor(a, rotate, trace));
        trace.SelectMany(a => a.TagObjects).Select(t => t.Value?.ToString())
            .Should().NotContain(v => v != null && (v.Contains(refreshToken) || v.Contains(Email)));
    }

    [Fact]
    public async Task Get_Collection_LoadsQuotesInConstantQueries()
    {
        // Arrange
        var spans = new SpanList();
        await using var factory = CreateFactory();
        await using var traced = WithSpans(factory, spans);
        var user = await factory.CreateUserAsync(Email, Password);   // same database as `traced`
        var setup = factory.CreateAuthedClient(user);
        var collectionId = await CreateCollectionWithQuotesAsync(setup, quoteCount: 10);
        var traceId = ActivityTraceId.CreateRandom();
        var request = Traced(HttpMethod.Get, $"/api/collections/{collectionId}", traceId);
        request.Headers.Authorization = setup.DefaultRequestHeaders.Authorization;

        // Act
        var response = await traced.CreateClient().SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var trace = await WaitForTraceAsync(spans, traceId);
        // Other live hosts nest duplicate EF spans under ours, so count only the outermost one per command.
        var ef = trace.Where(a => a.Source.Name == EfSourceName).ToList();
        var dbCommands = ef.Count(a => ef.All(p => p.SpanId != a.ParentSpanId));
        dbCommands.Should().BeInRange(1, 3);   // 0 would mean no EF spans were seen at all, not a fast query
    }

    [Fact]
    public async Task Request_WithIncomingTraceparent_ContinuesThatTrace()
    {
        // Arrange
        var spans = new SpanList();
        await using var factory = CreateFactory();
        await using var traced = WithSpans(factory, spans);
        var traceId = ActivityTraceId.CreateRandom();
        var parentSpanId = ActivitySpanId.CreateRandom();

        // Act
        await traced.CreateClient().SendAsync(Traced(HttpMethod.Get, "/api/quotes", traceId, parentSpanId: parentSpanId));

        // Assert
        var server = (await WaitForTraceAsync(spans, traceId)).Single(a => a.Kind == ActivityKind.Server);
        server.TraceId.Should().Be(traceId);
        server.ParentSpanId.Should().Be(parentSpanId);
    }

    [Fact]
    public async Task AddTelemetry_OtlpEndpointSet_RegistersOtlpExporter()
    {
        // Arrange
        await using var factory = CreateFactory();

        // Act
        var services = await RegisteredServicesAsync(factory, otlpEndpoint: "http://collector.test:4317");

        // Assert
        services.Should().Contain(d => d.ServiceType == typeof(IOptionsFactory<OtlpExporterOptions>));
    }

    [Fact]
    public async Task AddTelemetry_OtlpEndpointNotSet_RegistersNoOtlpExporter()
    {
        // Arrange
        await using var factory = CreateFactory();

        // Act
        var services = await RegisteredServicesAsync(factory, otlpEndpoint: null);

        // Assert
        services.Should().NotContain(d => d.ServiceType == typeof(IOptionsFactory<OtlpExporterOptions>));
    }

    [Fact]
    public async Task AddTelemetry_AppInsightsConnectionSet_RegistersAzureMonitor()
    {
        // Arrange
        await using var factory = CreateFactory();

        // Act
        var services = await RegisteredServicesAsync(factory, otlpEndpoint: null, appInsightsConnection: FakeAppInsightsConnection);

        // Assert
        services.Should().Contain(d => IsAzureMonitor(d));
    }

    [Fact]
    public async Task AddTelemetry_AppInsightsConnectionNotSet_RegistersNoAzureMonitor()
    {
        // Arrange
        await using var factory = CreateFactory();

        // Act
        var services = await RegisteredServicesAsync(factory, otlpEndpoint: null);

        // Assert
        services.Should().NotContain(d => IsAzureMonitor(d));
    }

    // ---- helpers ----

    // Well-formed but fake: the .invalid endpoint can never resolve, so nothing reaches Azure.
    private const string FakeAppInsightsConnection =
        "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://ingest.invalid/";

    private static bool IsAzureMonitor(ServiceDescriptor d) =>
        d.ServiceType.Namespace?.StartsWith("Azure.Monitor") == true
        || (!d.IsKeyedService && d.ImplementationType?.Namespace?.StartsWith("Azure.Monitor") == true);

    // AddOtlpExporter applies its endpoint lazily, so the observable difference is this registration.
    private static async Task<IServiceCollection> RegisteredServicesAsync(
        QuotesApiFactory factory, string? otlpEndpoint, string? appInsightsConnection = null)
    {
        IServiceCollection? captured = null;
        await using var app = factory.WithWebHostBuilder(b =>
        {
            if (otlpEndpoint is not null)
                b.UseSetting("OpenTelemetry:OtlpEndpoint", otlpEndpoint);
            if (appInsightsConnection is not null)
            {
                b.UseSetting("ApplicationInsights:ConnectionString", appInsightsConnection);
                b.UseSetting("AzureMonitor:EnableLiveMetrics", "false");     // no background connection attempts
                b.UseSetting("AzureMonitor:DisableOfflineStorage", "true");  // no retry files on disk
            }
            b.ConfigureTestServices(s => captured = s);
        });
        _ = app.Services;   // builds the host, which runs the callback above
        return captured!;
    }

    private static WebApplicationFactory<Program> WithSpans(QuotesApiFactory factory, SpanList spans) =>
        factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.ConfigureOpenTelemetryTracerProvider(t => t.AddInMemoryExporter(spans))));

    private static HttpRequestMessage Traced(HttpMethod method, string url, ActivityTraceId traceId,
        HttpContent? content = null, ActivitySpanId? parentSpanId = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };
        // 01 = sampled; with 00 the default ParentBased sampler would drop the whole trace.
        request.Headers.Add("traceparent", $"00-{traceId}-{parentSpanId ?? ActivitySpanId.CreateRandom()}-01");
        return request;
    }

    // The server span stops just after the client has its response, so wait for it.
    private static async Task<Activity[]> WaitForTraceAsync(SpanList spans, ActivityTraceId traceId)
    {
        for (var i = 0; i < 50; i++)
        {
            var trace = spans.Snapshot().Where(a => a.TraceId == traceId).ToArray();
            if (trace.Any(a => a.Kind == ActivityKind.Server))
                return trace;
            await Task.Delay(100);
        }
        throw new TimeoutException($"No server span arrived for trace {traceId}.");
    }

    private static bool HasAncestor(Activity span, Activity ancestor, Activity[] trace)
    {
        for (var parentId = span.ParentSpanId; parentId != default;)
        {
            if (parentId == ancestor.SpanId)
                return true;
            parentId = trace.FirstOrDefault(a => a.SpanId == parentId)?.ParentSpanId ?? default;
        }
        return false;
    }

    private static async Task<int> CreateCollectionWithQuotesAsync(HttpClient client, int quoteCount)
    {
        var collection = await client.PostAsJsonAsync("/api/collections", new CreateCollectionRequest("Traced"));
        collection.StatusCode.Should().Be(HttpStatusCode.Created);
        var collectionId = IdFromLocation(collection);

        for (var i = 0; i < quoteCount; i++)
        {
            var quote = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", $"Quote {i}"));
            quote.StatusCode.Should().Be(HttpStatusCode.Created);
            var add = await client.PostAsJsonAsync($"/api/collections/{collectionId}/items", new AddItemRequest(IdFromLocation(quote)));
            add.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        return collectionId;
    }

    private static int IdFromLocation(HttpResponseMessage response) =>
        int.Parse(response.Headers.Location!.OriginalString.Split('/').Last());

    private static async Task<string> LoginForRefreshTokenAsync(HttpClient client)
    {
        var login = await QuotesApiFactory.LoginAsync(client, Email, Password);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("refresh_token").GetString()!;
    }

    // The exporter writes from server threads while the test reads, so both sides take the lock.
    private sealed class SpanList : Collection<Activity>
    {
        protected override void InsertItem(int index, Activity item)
        {
            lock (this) base.InsertItem(index, item);
        }

        public Activity[] Snapshot()
        {
            lock (this) return [.. this];
        }
    }
}
