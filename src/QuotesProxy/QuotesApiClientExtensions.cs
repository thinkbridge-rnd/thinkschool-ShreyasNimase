using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace QuotesProxy;

public static class QuotesApiClientExtensions
{
    public static IServiceCollection AddQuotesApiClient(this IServiceCollection services)
    {
        services.AddHttpClient<QuotesApiForwarder>((sp, client) =>
            {
                client.BaseAddress = sp.GetRequiredService<IOptions<QuotesApiOptions>>().Value.BaseUrl;
                client.Timeout = TimeSpan.FromSeconds(30);   // below the 45 s limit Static Web Apps puts on API calls
            })
            // The client is shared by all users, so it must never store cookies.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = false });
        return services;
    }
}
