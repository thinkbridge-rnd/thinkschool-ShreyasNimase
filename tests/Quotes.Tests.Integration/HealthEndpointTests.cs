using System.Net;
using Quotes.Tests.Integration.Infrastructure;

namespace Quotes.Tests.Integration;

public abstract class HealthEndpointTests
{
    protected abstract QuotesApiFactory CreateFactory();

    [Fact]
    public async Task Get_Health_Anonymous_Returns200Healthy()
    {
        // Arrange
        await using var factory = CreateFactory();
        var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }
}
