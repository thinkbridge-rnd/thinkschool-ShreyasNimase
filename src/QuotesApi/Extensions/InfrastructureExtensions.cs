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
        var provider = configuration["Database:Provider"] ?? "Sqlite";

        if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            var sqlServerConnectionString = configuration.GetConnectionString("Quotes")
                ?? throw new InvalidOperationException(
                    "Database:Provider is SqlServer but ConnectionStrings:Quotes is not set.");

            // Retry on failure: Azure SQL drops connections briefly on failover/throttling.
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

        services.AddScoped<IQuoteRepository, QuoteRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICollectionRepository, CollectionRepository>();
        services.AddScoped<IProcessedMessageStore, ProcessedMessageStore>();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();
        services.AddSingleton<IClock, SystemClock>();
        services.AddQuoteDeletedMessaging(configuration);
        services.AddQuoteCaching(configuration);

        return services;
    }
}
