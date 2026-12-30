using System.Net;
using System.Net.Http.Json;
using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using QuotesApi.Data;
using QuotesApi.Dtos;
using QuotesApi.Messaging;

namespace Quotes.Tests.Integration;

[Trait("Db", "Sqlite")]
public class QuoteDeletedPublishingTests
{
    [Fact]
    public async Task DeleteQuote_PublishFails_Returns204()
    {
        // Arrange
        await using var factory = new SqliteQuotesApiFactory();
        await using var failing = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IQuoteDeletedPublisher>();
            services.AddSingleton<IQuoteDeletedPublisher>(new ServiceBusQuoteDeletedPublisher(
                new FailingSender(), NullLogger<ServiceBusQuoteDeletedPublisher>.Instance));
        }));
        var user = await factory.CreateUserAsync("ada@test.local", "Passw0rd!");
        var client = failing.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            factory.CreateAuthedClient(user).DefaultRequestHeaders.Authorization;
        var created = await client.PostAsJsonAsync("/api/quotes", new CreateQuoteRequest("Ada", "Hello"));
        // Two hosts share this database, and each runs a relay.
        await factory.Services.StopOutboxRelayAsync();
        await failing.Services.StopOutboxRelayAsync();

        // Act
        var response = await client.DeleteAsync(created.Headers.Location);
        await failing.Services.DispatchOutboxOnceAsync();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var scope = failing.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
        var row = await db.OutboxMessages.AsNoTracking().SingleAsync();
        row.SentAtUtc.Should().BeNull();
        row.Attempts.Should().Be(1);
    }

    [Fact]
    public async Task TestAuthFactory_UserSecretsHaveNamespace_UsesInMemoryPublisher()
    {
        // Arrange
        await using var factory = TestAuth.CreateFactory();

        // Act
        var publisher = factory.Services.GetRequiredService<IQuoteDeletedPublisher>();

        // Assert
        publisher.Should().BeOfType<InMemoryQuoteDeletedPublisher>();
    }

    private sealed class FailingSender : ServiceBusSender
    {
        public override Task SendMessageAsync(ServiceBusMessage message, CancellationToken cancellationToken = default) =>
            throw new ServiceBusException("down", ServiceBusFailureReason.ServiceCommunicationProblem);
    }
}
