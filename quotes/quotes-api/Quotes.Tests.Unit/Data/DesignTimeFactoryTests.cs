using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;

namespace Quotes.Tests.Unit.Data;

// Pins the Day 3 trap where the derived factory hijacked `--context QuoteDbContext`.
// GetMigrations() reads the migration types from the assembly; nothing connects to a database.
public class DesignTimeFactoryTests
{
    [Fact]
    public void QuoteDbContextFactory_CreateDbContext_UsesSqliteAndSqliteMigrations()
    {
        // Arrange
        var factory = new QuoteDbContextDesignTimeFactory();

        // Act
        using var db = factory.CreateDbContext([]);

        // Assert
        db.Should().BeOfType<QuoteDbContext>();
        db.Database.ProviderName.Should().Be("Microsoft.EntityFrameworkCore.Sqlite");
        db.Database.GetMigrations().Should().Contain(m => m.EndsWith("_InitialCreate"))
            .And.NotContain(m => m.EndsWith("_InitialSqlServer"));
    }

    [Fact]
    public void SqlServerFactory_CreateDbContext_UsesSqlServerAndSqlServerMigrations()
    {
        // Arrange
        var factory = new SqlServerQuoteDbContextDesignTimeFactory();

        // Act
        using var db = factory.CreateDbContext([]);

        // Assert
        db.Database.ProviderName.Should().Be("Microsoft.EntityFrameworkCore.SqlServer");
        db.Database.GetMigrations().Should().ContainSingle()
            .Which.Should().EndWith("_InitialSqlServer");
    }
}
