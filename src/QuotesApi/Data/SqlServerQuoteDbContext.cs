using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QuotesApi.Data;

// Separate type so EF keeps a separate migration set per provider.
public class SqlServerQuoteDbContext(DbContextOptions<SqlServerQuoteDbContext> options) : QuoteDbContext(options);

// Design-time only; adding a migration never connects, so a placeholder connection string is enough.
public sealed class SqlServerQuoteDbContextDesignTimeFactory : IDesignTimeDbContextFactory<SqlServerQuoteDbContext>
{
    public SqlServerQuoteDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SqlServerQuoteDbContext>()
            .UseSqlServer("Server=localhost;Database=quotes_design_time;Integrated Security=true;TrustServerCertificate=true")
            .Options);
}

// Without this, `dotnet ef --context QuoteDbContext` would pick the derived SQL Server factory.
public sealed class QuoteDbContextDesignTimeFactory : IDesignTimeDbContextFactory<QuoteDbContext>
{
    public QuoteDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<QuoteDbContext>()
            .UseSqlite("Data Source=quotes.db")
            .Options);
}
