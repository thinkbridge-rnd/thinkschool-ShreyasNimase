using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuotesApi.Data;

namespace Quotes.Tests.Integration.Infrastructure;

public sealed class SqliteQuotesApiFactory : QuotesApiFactory
{
    // A file, not a shared in-memory connection: requests and the background worker each need their own.
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.db");

    protected override void ConfigureDatabase(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Remove IDbContextOptionsConfiguration<T> too (EF Core 9+), or the real quotes.db is used.
            services.RemoveAll<DbContextOptions<QuoteDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<QuoteDbContext>>();
            services.AddDbContext<QuoteDbContext>(o => o.UseSqlite($"Data Source={_dbPath};Pooling=False"));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) File.Delete(_dbPath);
    }
}
