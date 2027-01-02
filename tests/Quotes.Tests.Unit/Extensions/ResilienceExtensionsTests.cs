using System.Net;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly.CircuitBreaker;
using Polly.RateLimiting;
using Quotes.Tests.Unit.TestDoubles;
using QuotesApi.Auth;
using QuotesApi.Extensions;
using Xunit.Abstractions;

namespace Quotes.Tests.Unit.Extensions;

public class ResilienceExtensionsTests(ITestOutputHelper output)
{
    private const string _metadataUrl = "https://login.example.test/tenant/v2.0/.well-known/openid-configuration";

    // 10 ms base delay so retries take milliseconds; placeholder GUIDs, not a real tenant.
    private static readonly IConfiguration _config = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Resilience:RetryBaseDelay"] = "00:00:00.010",
            ["Entra:TenantId"] = "00000000-0000-0000-0000-000000000001",
            ["Entra:ClientId"] = "00000000-0000-0000-0000-000000000002",
        })
        .Build();

    [Fact]
    public async Task EntraBackchannel_TransientFailures_RetriesThenSucceeds()
    {
        // Arrange
        var handler = new SequenceHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
        var logs = new TestOutputLoggerProvider(output);
        using var sp = BuildServices(handler, logs).BuildServiceProvider();
        var client = sp.GetRequiredService<IHttpClientFactory>().CreateClient(ResilienceExtensions.EntraBackchannel);

        // Act
        using var response = await client.GetAsync(_metadataUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.Calls.Should().Be(3);
        RetryWarnings(logs).Should().HaveCount(2);
    }

    [Fact]
    public async Task EntraBackchannel_AlwaysFailing_GivesUpAndSurfacesFailure()
    {
        // Arrange
        var handler = new SequenceHandler(HttpStatusCode.ServiceUnavailable);
        var logs = new TestOutputLoggerProvider(output);
        using var sp = BuildServices(handler, logs).BuildServiceProvider();
        var client = sp.GetRequiredService<IHttpClientFactory>().CreateClient(ResilienceExtensions.EntraBackchannel);

        // Act
        using var response = await client.GetAsync(_metadataUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        handler.Calls.Should().Be(4);
        RetryWarnings(logs).Should().HaveCount(3);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task EntraBackchannel_UnsafeMethodFails_IsNotRetried(string method)
    {
        // Arrange: a retried POST could create the thing twice, so only idempotent calls may be retried.
        var handler = new SequenceHandler(HttpStatusCode.ServiceUnavailable);
        var logs = new TestOutputLoggerProvider(output);
        using var sp = BuildServices(handler, logs).BuildServiceProvider();
        var client = sp.GetRequiredService<IHttpClientFactory>().CreateClient(ResilienceExtensions.EntraBackchannel);

        // Act
        using var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), _metadataUrl));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        handler.Calls.Should().Be(1);
        RetryWarnings(logs).Should().BeEmpty();
    }

    [Fact]
    public async Task EntraBackchannel_SustainedFailure_OpensThenRecovers()
    {
        // Arrange: POST is not retried, so each call is exactly one attempt.
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Resilience:MinimumThroughput"] = "2",
                ["Resilience:BreakDuration"] = "00:00:30",
            })
            .Build();
        var handler = new SequenceHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
        var logs = new TestOutputLoggerProvider(output);
        var time = new ManualTimeProvider();
        var services = BuildServices(handler, logs, config);
        services.AddSingleton<TimeProvider>(time);
        using var sp = services.BuildServiceProvider();
        var client = sp.GetRequiredService<IHttpClientFactory>().CreateClient(ResilienceExtensions.EntraBackchannel);

        // Act
        using var firstFailure = await client.PostAsync(_metadataUrl, null);
        using var secondFailure = await client.PostAsync(_metadataUrl, null);
        var whileOpen = () => client.PostAsync(_metadataUrl, null);
        await whileOpen.Should().ThrowAsync<BrokenCircuitException>();
        var callsWhileOpen = handler.Calls;
        time.Advance(TimeSpan.FromSeconds(31));
        using var trial = await client.PostAsync(_metadataUrl, null);

        // Assert
        firstFailure.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        secondFailure.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        callsWhileOpen.Should().Be(2);
        trial.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.Calls.Should().Be(3);
        CircuitLogs(logs).Should().SatisfyRespectively(
            opened => opened.Should().StartWith("Circuit opened"),
            halfOpen => halfOpen.Should().StartWith("Circuit half-open"),
            closed => closed.Should().StartWith("Circuit closed"));
    }

    [Fact]
    public async Task EntraBackchannel_BulkheadFull_RejectsExtraCall()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Resilience:MaxConcurrentRequests"] = "1",
                ["Resilience:QueueLimit"] = "0",
            })
            .Build();
        var handler = new HeldHandler();
        var logs = new TestOutputLoggerProvider(output);
        using var sp = BuildServices(handler, logs, config).BuildServiceProvider();
        var client = sp.GetRequiredService<IHttpClientFactory>().CreateClient(ResilienceExtensions.EntraBackchannel);
        using var extraCallTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));

        // Act
        var heldCall = client.GetAsync(_metadataUrl);
        await handler.Started.WaitAsync(TimeSpan.FromSeconds(1));
        var extraCall = () => client.GetAsync(_metadataUrl, extraCallTimeout.Token);

        // Assert
        await extraCall.Should().ThrowAsync<RateLimiterRejectedException>();
        handler.Calls.Should().Be(1);
        handler.Release();
        using var response = await heldCall;
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task EntraBearer_UsesResilientBackchannel()
    {
        // Arrange
        var handler = new SequenceHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
        var logs = new TestOutputLoggerProvider(output);
        var services = BuildServices(handler, logs);
        services.AddJwtAuth(_config);
        using var sp = services.BuildServiceProvider();

        // Act
        var bearer = sp.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(AuthSchemes.Entra);
        using var response = await bearer.Backchannel.GetAsync(_metadataUrl);

        // Assert
        bearer.Backchannel.Should().NotBeNull();
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.Calls.Should().Be(2);   // the 503 was retried, so this client runs the pipeline
        RetryWarnings(logs).Should().ContainSingle();
    }

    private static ServiceCollection BuildServices(
        HttpMessageHandler handler, TestOutputLoggerProvider logs, IConfiguration? config = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(logs));
        services.AddResilientHttpClients(config ?? _config);
        services.AddHttpClient(ResilienceExtensions.EntraBackchannel)
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        return services;
    }

    private static IEnumerable<string> RetryWarnings(TestOutputLoggerProvider logs) => logs.Entries
        .Where(e => e.Category == "QuotesApi.Resilience" && e.Level == LogLevel.Warning && e.Message.StartsWith("Retry "))
        .Select(e => e.Message);

    private static IEnumerable<string> CircuitLogs(TestOutputLoggerProvider logs) => logs.Entries
        .Where(e => e.Category == "QuotesApi.Resilience" && e.Message.StartsWith("Circuit "))
        .Select(e => e.Message);

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private sealed class HeldHandler : HttpMessageHandler
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _calls;

        public int Calls => _calls;
        public Task Started => _started.Task;
        public void Release() => _released.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _calls);
            _started.TrySetResult();
            await _released.Task.WaitAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
