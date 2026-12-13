using System.Net;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quotes.Tests.Unit.TestDoubles;
using QuotesApi.Auth;
using QuotesApi.Extensions;
using Xunit.Abstractions;

namespace Quotes.Tests.Unit.Extensions;

public class ResilienceExtensionsTests(ITestOutputHelper output)
{
    private const string MetadataUrl = "https://login.example.test/tenant/v2.0/.well-known/openid-configuration";

    // 10 ms base delay so retries take milliseconds; placeholder GUIDs, not a real tenant.
    private static readonly IConfiguration Config = new ConfigurationBuilder()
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
        using var response = await client.GetAsync(MetadataUrl);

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
        using var response = await client.GetAsync(MetadataUrl);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);   // final failure reaches the caller
        handler.Calls.Should().Be(4);                                          // 1 try + 3 retries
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
        using var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), MetadataUrl));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        handler.Calls.Should().Be(1);
        RetryWarnings(logs).Should().BeEmpty();
    }

    [Fact]
    public async Task EntraBearer_UsesResilientBackchannel()
    {
        // Arrange
        var handler = new SequenceHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK);
        var logs = new TestOutputLoggerProvider(output);
        var services = BuildServices(handler, logs);
        services.AddJwtAuth(Config);
        using var sp = services.BuildServiceProvider();

        // Act
        var bearer = sp.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(AuthSchemes.Entra);
        using var response = await bearer.Backchannel.GetAsync(MetadataUrl);

        // Assert
        bearer.Backchannel.Should().NotBeNull();
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        handler.Calls.Should().Be(2);   // the 503 was retried, so this client runs the pipeline
        RetryWarnings(logs).Should().ContainSingle();
    }

    private static ServiceCollection BuildServices(HttpMessageHandler handler, TestOutputLoggerProvider logs)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(logs));
        services.AddResilientHttpClients(Config);
        services.AddHttpClient(ResilienceExtensions.EntraBackchannel)
            .ConfigurePrimaryHttpMessageHandler(() => handler);   // fake network: no real call leaves the test
        return services;
    }

    private static IEnumerable<string> RetryWarnings(TestOutputLoggerProvider logs) => logs.Entries
        .Where(e => e.Category == "QuotesApi.Resilience" && e.Level == LogLevel.Warning && e.Message.StartsWith("Retry "))
        .Select(e => e.Message);
}
