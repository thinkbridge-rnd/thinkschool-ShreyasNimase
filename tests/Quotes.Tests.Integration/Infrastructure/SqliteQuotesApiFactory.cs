using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuotesApi.Data;

namespace Quotes.Tests.Integration.Infrastructure;

public sealed class SqliteQuotesApiFactory : QuotesApiFactory
{
    // In-memory SQLite lives only while a connection is open, so one is kept open for the factory's lifetime.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public SqliteQuotesApiFactory()
    {
        _connection.Open();
    }

    protected override void ConfigureDatabase(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Remove IDbContextOptionsConfiguration<T> too (EF Core 9+), or the real quotes.db is used.
            services.RemoveAll<DbContextOptions<QuoteDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<QuoteDbContext>>();
            services.AddDbContext<QuoteDbContext>(o => o.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _connection.DisposeAsync();
    }
}
