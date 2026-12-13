using System.Text;
using Microsoft.Extensions.Configuration;
using QuotesApi.Auth;

namespace Quotes.Tests.Unit.Configuration;

// Builds config in the same order WebApplication.CreateBuilder does:
// appsettings.json -> appsettings.{Environment}.json -> (user-secrets in Dev) -> env vars.
// Later sources win. Env vars use a unique prefix so parallel tests can't see each other's.
public class ConfigurationPrecedenceTests
{
    private const string BaseJson = """{ "Jwt": { "AccessTokenLifetime": "00:15:00" } }""";
    private const string DevJson  = """{ "Jwt": { "AccessTokenLifetime": "00:10:00" } }""";

    private static TimeSpan Resolve(bool withDevFile, string? envVarName, string? envValue)
    {
        var prefix = $"QTEST_{Guid.NewGuid():N}_";
        if (envVarName is not null)
            Environment.SetEnvironmentVariable(prefix + envVarName, envValue);
        try
        {
            var builder = new ConfigurationBuilder()
                .AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(BaseJson)));
            if (withDevFile)
                builder.AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(DevJson)));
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
    [InlineData(false, null, "00:15:00")]                        // only appsettings.json
    [InlineData(true, null, "00:10:00")]                         // Development file beats base
    [InlineData(true, "Jwt__AccessTokenLifetime", "00:02:00")]   // env var beats both
    [InlineData(false, "Jwt__AccessTokenLifetime", "00:02:00")]  // env var beats base alone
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
        // "__" maps to ":" (Linux env var names can't contain ':'). One "_" is just part of the name,
        // so it becomes an unrelated key and silently changes nothing.

        // Act
        var lifetime = Resolve(withDevFile: true, "Jwt_AccessTokenLifetime", "00:02:00");

        // Assert
        lifetime.Should().Be(TimeSpan.FromMinutes(10));
    }
}
