using QuotesApi.Extensions;

namespace Quotes.Tests.Unit.Extensions;

public class TelemetryExtensionsTests
{
    [Theory]
    [InlineData("https://centralindia-0.in.applicationinsights.azure.com/v2.1/track")]
    [InlineData("https://CentralIndia-0.IN.ApplicationInsights.Azure.com/v2.1/track")]
    public void IsAzureMonitorIngestion_ExporterUpload_True(string url)
    {
        // Arrange
        var request = new HttpRequestMessage(HttpMethod.Post, url);

        // Act
        var result = TelemetryExtensions.IsAzureMonitorIngestion(request);

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [InlineData("https://login.microsoftonline.com/tenant/v2.0/.well-known/openid-configuration")]
    [InlineData("https://kv-quotes-sn01.vault.azure.net/secrets")]
    [InlineData("https://applicationinsights.azure.com.evil.test/track")]   // suffix match, not "contains"
    public void IsAzureMonitorIngestion_OtherCalls_False(string url)
    {
        // Arrange
        var request = new HttpRequestMessage(HttpMethod.Get, url);

        // Act
        var result = TelemetryExtensions.IsAzureMonitorIngestion(request);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void IsAzureMonitorIngestion_NoUri_False()
    {
        // Arrange
        var request = new HttpRequestMessage();

        // Act
        var result = TelemetryExtensions.IsAzureMonitorIngestion(request);

        // Assert
        result.Should().BeFalse();
    }
}
