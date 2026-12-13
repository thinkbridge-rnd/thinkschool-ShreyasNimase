using Microsoft.EntityFrameworkCore;
using QuotesApi.Data;
using QuotesApi.Middleware;
using QuotesApi.Repositories;
using QuotesApi.Time;

namespace QuotesApi.Extensions;

public static class InfrastructureExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        // Database:Provider picks the database. Default Sqlite, so dev and existing tests are unchanged.
        var provider = configuration["Database:Provider"] ?? "Sqlite";

        if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            var sqlServerConnectionString = configuration.GetConnectionString("Quotes")
                ?? throw new InvalidOperationException(
                    "Database:Provider is SqlServer but ConnectionStrings:Quotes is not set.");

            // Resolved as QuoteDbContext everywhere; the subclass carries the SQL Server migrations.
            // EnableRetryOnFailure: Azure SQL drops connections briefly on failover/throttling; EF retries those.
            services.AddDbContext<QuoteDbContext, SqlServerQuoteDbContext>(
                options => options.UseSqlServer(sqlServerConnectionString, sql => sql.EnableRetryOnFailure()));
        }
        else if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var connectionString = configuration.GetConnectionString("Quotes")
                ?? "Data Source=quotes.db";

            services.AddDbContext<QuoteDbContext>(options => options.UseSqlite(connectionString));
        }
        else
        {
            throw new InvalidOperationException(
                $"Unknown Database:Provider '{provider}'. Use Sqlite or SqlServer.");
        }

        // Lifetimes, and why:
        //   Scoped    - repositories: they use QuoteDbContext, which lives for one HTTP request.
        //   Singleton - IClock: stateless and thread-safe, so one shared instance is enough (and tests swap it).
        //   Transient - none on purpose. Nothing here is cheap, stateless AND needs a fresh instance per use,
        //               so a transient would only add allocations. (AddHttpClient registers its own handlers
        //               as transient: that is the framework's reason, because HttpClient handlers are pooled.)
        services.AddScoped<IQuoteRepository, QuoteRepository>();
        services.AddScoped<ICollectionRepository, CollectionRepository>();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();
        services.AddSingleton<IClock, SystemClock>();            // stateless, shared by all

        return services;
    }
}