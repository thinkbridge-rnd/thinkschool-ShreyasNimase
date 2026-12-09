using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuotesApi.Data;

namespace Quotes.Tests.Integration.Infrastructure;

// The piece 6 database: in-memory SQLite. Fast and needs no Docker, but it is not SQL Server.
public sealed class SqliteQuotesApiFactory : QuotesApiFactory
{
    // An in-memory SQLite database exists only while a connection to it is open. We open one here
    // and keep it open for the factory's lifetime; every DbContext in the app reuses it.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public SqliteQuotesApiFactory()
    {
        _connection.Open();
    }

    protected override void ConfigureDatabase(IWebHostBuilder builder)
    {
        // Runs AFTER Program.cs registered its services, so we remove the real ones and add ours.
        builder.ConfigureTestServices(services =>
        {
            // Both must go. Since EF Core 9, AddDbContext also registers an
            // IDbContextOptionsConfiguration<T>; if it stays, the app's UseSqlite("quotes.db")
            // is applied too and the tests silently hit the real file.
            services.RemoveAll<DbContextOptions<QuoteDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<QuoteDbContext>>();
            services.AddDbContext<QuoteDbContext>(o => o.UseSqlite(_connection));
        });
    }

    // Close the connection last: that is what deletes the in-memory database.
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
