using System.Text;
using Microsoft.Extensions.Configuration;
using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Configuration;

public class ConfigurationPrecedenceTests
{
    private const string _baseJson = """{ "Jwt": { "AccessTokenLifetime": "00:15:00" } }""";
    private const string _devJson = """{ "Jwt": { "AccessTokenLifetime": "00:10:00" } }""";

    private static TimeSpan Resolve(bool withDevFile, string? envVarName, string? envValue)
    {
        var prefix = $"QTEST_{Guid.NewGuid():N}_";
        if (envVarName is not null)
            Environment.SetEnvironmentVariable(prefix + envVarName, envValue);
        try
        {
            var builder = new ConfigurationBuilder()
                .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(_baseJson)));
            if (withDevFile)
                builder.AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(_devJson)));
            builder.AddEnvironmentVariables(prefix);

            var jwt = builder.Build().GetSection(JwtOptions.SectionName).Get<JwtOptions>()!;
            return jwt.AccessTokenLifetime;
        }
        finally
        {
            if (envVarName is not null)
                Environment.SetEnvironmentVariable(prefix + envVarName, null);
        }
    }

    [Theory]
    [InlineData(false, null, "00:15:00")]
    [InlineData(true, null, "00:10:00")]
    [InlineData(true, "Jwt__AccessTokenLifetime", "00:02:00")]
    [InlineData(false, "Jwt__AccessTokenLifetime", "00:02:00")]
    public void Resolve_LaterSourceWins(bool withDevFile, string? envVarName, string expected)
    {
        // Act
        var lifetime = Resolve(withDevFile, envVarName, "00:02:00");

        // Assert
        lifetime.Should().Be(TimeSpan.Parse(expected));
    }

    [Fact]
    public void Resolve_EnvVarWithSingleUnderscore_IsIgnored()
    {
        // Act
        var lifetime = Resolve(withDevFile: true, "Jwt_AccessTokenLifetime", "00:02:00");

        // Assert
        lifetime.Should().Be(TimeSpan.FromMinutes(10));
    }
}
