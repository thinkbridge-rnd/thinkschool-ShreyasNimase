using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Quotes.Tests.Unit.TestDoubles;
using QuotesApi.Auth;
using QuotesApi.Extensions;
using QuotesApi.Models;

namespace Quotes.Tests.Unit.Configuration;

// The three options interfaces, side by side, against the app's REAL registration (AddJwtAuth):
// IOptions freezes, IOptionsSnapshot re-reads per scope (request), IOptionsMonitor re-reads live.
// "appsettings.json changed" is simulated by writing to the config and calling Reload(),
// which fires the same change token the JSON file watcher fires.
public class OptionsLifetimeTests
{
    private static (IConfigurationRoot Root, ServiceProvider Services) Build()
    {
        var root = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "quotes-api",
                ["Jwt:Audience"] = "quotes-clients",
                ["Jwt:Key"] = Convert.ToBase64String(new byte[32]),
                ["Jwt:AccessTokenLifetime"] = "00:15:00",
                ["Jwt:RefreshTokenLifetime"] = "7.00:00:00",
            })
            .Build();
        var services = new ServiceCollection().AddJwtAuth(root).BuildServiceProvider();
        return (root, services);
    }

    private static void ChangeAccessLifetime(IConfigurationRoot root, string value)
    {
        root["Jwt:AccessTokenLifetime"] = value;
        root.Reload();
    }

    [Fact]
    public void AfterReload_MonitorSeesNewValue_IOptionsDoesNot()
    {
        // Arrange
        var (root, services) = Build();
        var options = services.GetRequiredService<IOptions<JwtOptions>>();
        var monitor = services.GetRequiredService<IOptionsMonitor<JwtOptions>>();
        _ = options.Value;   // IOptions computes once, on first read

        // Act
        ChangeAccessLifetime(root, "00:05:00");

        // Assert
        options.Value.AccessTokenLifetime.Should().Be(TimeSpan.FromMinutes(15));
        monitor.CurrentValue.AccessTokenLifetime.Should().Be(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void AfterReload_OldScopeSnapshotKeepsValue_NewScopeSeesNewValue()
    {
        // Arrange
        var (root, services) = Build();
        using var oldScope = services.CreateScope();   // a request that was already running
        var oldSnapshot = oldScope.ServiceProvider.GetRequiredService<IOptionsSnapshot<JwtOptions>>();
        _ = oldSnapshot.Value;

        // Act
        ChangeAccessLifetime(root, "00:05:00");
        using var newScope = services.CreateScope();   // the next request
        var newSnapshot = newScope.ServiceProvider.GetRequiredService<IOptionsSnapshot<JwtOptions>>();

        // Assert
        oldSnapshot.Value.AccessTokenLifetime.Should().Be(TimeSpan.FromMinutes(15));
        newSnapshot.Value.AccessTokenLifetime.Should().Be(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void AfterReload_MonitorOnChangeFiresWithNewValue()
    {
        // Arrange
        var (root, services) = Build();
        var monitor = services.GetRequiredService<IOptionsMonitor<JwtOptions>>();
        JwtOptions? received = null;
        using var subscription = monitor.OnChange(o => received = o);

        // Act
        ChangeAccessLifetime(root, "00:05:00");

        // Assert
        received.Should().NotBeNull();
        received!.AccessTokenLifetime.Should().Be(TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void AfterReload_TokenServiceMintsWithNewLifetime_NoRestart()
    {
        // Arrange
        var (root, services) = Build();
        var monitor = services.GetRequiredService<IOptionsMonitor<JwtOptions>>();
        var sut = new TokenService(monitor, new FakeClock(DateTimeOffset.UtcNow));
        var user = User.Create("ana@example.com", "bcrypt-hash");
        sut.CreateTokens(user).ExpiresIn.Should().Be(900);

        // Act
        ChangeAccessLifetime(root, "00:05:00");

        // Assert: same singleton instance, new lifetime
        sut.CreateTokens(user).ExpiresIn.Should().Be(300);
    }

    [Fact]
    public void AfterInvalidReload_MonitorThrowsValidationError()
    {
        // Arrange
        var (root, services) = Build();
        var monitor = services.GetRequiredService<IOptionsMonitor<JwtOptions>>();
        _ = monitor.CurrentValue;   // valid at "startup"

        // Act: the monitor rebuilds the value inside the reload callback, so the failure can
        // surface from Reload() itself; we only care what readers see afterwards.
        _ = Record.Exception(() => ChangeAccessLifetime(root, "00:00:00"));

        // Assert: validation runs on every rebuild, not only at startup
        var read = () => monitor.CurrentValue;
        read.Should().Throw<OptionsValidationException>()
            .WithMessage("*Jwt:AccessTokenLifetime must be positive*");
    }
}
