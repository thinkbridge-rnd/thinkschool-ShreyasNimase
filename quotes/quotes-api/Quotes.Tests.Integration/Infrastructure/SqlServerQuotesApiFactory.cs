using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using QuotesApi.Data;

namespace Quotes.Tests.Integration.Infrastructure;

// Real SQL Server 2022 (the Testcontainers container from SqlServerContainerFixture).
// The container is shared by the whole run; isolation comes from giving every factory (= every
// test) its OWN database on that server: quotes_<guid>. The app's own startup (Program.cs ->
// MigrateAsync) creates it and applies the SQL Server migrations; DisposeAsync drops it.
public sealed class SqlServerQuotesApiFactory : QuotesApiFactory
{
    private readonly string _connectionString;
    private bool _hostStarted;

    public SqlServerQuotesApiFactory(string serverConnectionString)
    {
        _connectionString = new SqlConnectionStringBuilder(serverConnectionString)
        {
            InitialCatalog = "quotes_" + Guid.NewGuid().ToString("N"),
        }.ConnectionString;
    }

    protected override void ConfigureDatabase(IWebHostBuilder builder)
    {
        // No service swapping: the app reads these in AddInfrastructure and registers
        // SqlServerQuoteDbContext itself, exactly as it would in production.
        builder.UseSetting("Database:Provider", "SqlServer");
        builder.UseSetting("ConnectionStrings:Quotes", _connectionString);
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        _hostStarted = true;
        return host;
    }

    public override async ValueTask DisposeAsync()
    {
        // Drop this test's database while the app's services still exist. Only if the host ever
        // started: touching Services on an unstarted factory would boot the app just to delete.
        if (_hostStarted)
        {
            using var scope = Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<QuoteDbContext>().Database.EnsureDeletedAsync();
        }

        await base.DisposeAsync();
    }
}
