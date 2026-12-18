using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using QuotesApi.Data;

namespace Quotes.Tests.Integration.Infrastructure;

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
        // Drop only if the host started: touching Services would otherwise boot the app just to delete.
        if (_hostStarted)
        {
            using var scope = Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<QuoteDbContext>().Database.EnsureDeletedAsync();
        }

        await base.DisposeAsync();
    }
}
