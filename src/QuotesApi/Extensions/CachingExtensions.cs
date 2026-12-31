using Microsoft.Extensions.Caching.Hybrid;
using QuotesApi.Caching;

namespace QuotesApi.Extensions;

public static class CachingExtensions
{
    public static IServiceCollection AddQuoteCaching(
        this IServiceCollection services, IConfiguration configuration)
    {
        var redis = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis))
            services.AddStackExchangeRedisCache(options => options.Configuration = redis);

        services.AddHybridCache(options => options.DefaultEntryOptions = new HybridCacheEntryOptions
        {
            Expiration = TimeSpan.FromSeconds(30),
            LocalCacheExpiration = TimeSpan.FromSeconds(10)
        });

        services.AddSingleton<QuoteListCache>();

        return services;
    }
}
