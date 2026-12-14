using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuotesApi.Data;
using QuotesApi.Extensions;

namespace Quotes.Tests.Unit.Extensions;

public class InfrastructureExtensionsTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void AddInfrastructure_SqlServerWithoutConnectionString_Throws()
    {
        // Arrange
        var config = Config(new() { ["Database:Provider"] = "SqlServer" });

        // Act
        var act = () => new ServiceCollection().AddInfrastructure(config);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*ConnectionStrings:Quotes*");
    }

    [Fact]
    public void AddInfrastructure_UnknownProvider_ThrowsNamingTheValue()
    {
        // Without the unknown-provider guard, a typo silently falls back to SQLite.
        // Arrange
        var config = Config(new() { ["Database:Provider"] = "SqlSever" });

        // Act
        var act = () => new ServiceCollection().AddInfrastructure(config);

        // Assert
        act.Should().Throw<InvalidOperationException>().WithMessage("*'SqlSever'*");
    }

    [Fact]
    public void AddInfrastructure_LowerCaseSqlServer_ResolvesSqlServerContext()
    {
        // Arrange
        var config = Config(new()
        {
            ["Database:Provider"] = "sqlserver",
            ["ConnectionStrings:Quotes"] = "Server=unused;Database=unused",  // never opened
        });
        using var provider = new ServiceCollection().AddInfrastructure(config).BuildServiceProvider();
        using var scope = provider.CreateScope();

        // Act
        var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();

        // Assert
        db.Should().BeOfType<SqlServerQuoteDbContext>();
    }
}
