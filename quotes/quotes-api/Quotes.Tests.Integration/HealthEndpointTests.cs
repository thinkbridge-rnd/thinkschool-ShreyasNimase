using System.Net;
using Quotes.Tests.Integration.Infrastructure;

namespace Quotes.Tests.Integration;

// Abstract: Sqlite/ and SqlServer/ subclasses run these same tests on each database.
public abstract class HealthEndpointTests
{
    protected abstract QuotesApiFactory CreateFactory();

    [Fact]
    public async Task Get_Health_Anonymous_Returns200Healthy()
    {
        // Arrange
        await using var factory = CreateFactory();
        var client = factory.CreateClient();   // no Bearer token, like a container probe

        // Act
        var response = await client.GetAsync("/health");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }
}
