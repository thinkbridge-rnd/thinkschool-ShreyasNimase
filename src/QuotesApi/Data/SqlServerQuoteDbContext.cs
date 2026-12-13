using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QuotesApi.Data;

// Same model as QuoteDbContext, but its own type, so EF keeps a separate set of migrations for it.
// Migrations are generated for ONE provider (column types, identity annotations): the SQLite ones
// in Migrations/ belong to QuoteDbContext, the SQL Server ones in Migrations/SqlServer to this class.
// EF matches a migration to its context by the exact type in [DbContext(typeof(...))].
public class SqlServerQuoteDbContext : QuoteDbContext
{
    public SqlServerQuoteDbContext(DbContextOptions<SqlServerQuoteDbContext> options) : base(options)
    {
    }
}

// Used only by `dotnet ef` (migrations add / list). The app normally registers this context only
// when Database:Provider is SqlServer, so the tools can't get it from the host. Adding a migration
// never connects, so a placeholder connection string is enough; no real server or password.
public sealed class SqlServerQuoteDbContextDesignTimeFactory : IDesignTimeDbContextFactory<SqlServerQuoteDbContext>
{
    public SqlServerQuoteDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqlServerQuoteDbContext>()
            .UseSqlServer("Server=localhost;Database=quotes_design_time;Integrated Security=true;TrustServerCertificate=true")
            .Options);
}

// Needed as soon as the factory above exists: `dotnet ef` treats a factory for a DERIVED context as
// a match for the base type too, so `--context QuoteDbContext` would silently get the SQL Server
// context (and SQL Server migrations). This pins QuoteDbContext to SQLite, same default as the app.
public sealed class QuoteDbContextDesignTimeFactory : IDesignTimeDbContextFactory<QuoteDbContext>
{
    public QuoteDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<QuoteDbContext>()
            .UseSqlite("Data Source=quotes.db")
            .Options);
}
