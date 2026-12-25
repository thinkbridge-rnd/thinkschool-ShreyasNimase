using Azure.Core;
using Azure.Identity;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using QuotesProxy;

var builder = FunctionsApplication.CreateBuilder(args);
builder.ConfigureFunctionsWebApplication();

builder.Services.AddOptions<QuotesApiOptions>()
    .Bind(builder.Configuration.GetSection(QuotesApiOptions.SectionName))
    .Validate(o => o.BaseUrl?.Scheme == Uri.UriSchemeHttps, "QuotesApi:BaseUrl must be an https URL.")
    .Validate(o => Guid.TryParse(o.ClientId, out _), "QuotesApi:ClientId must be a GUID.")
    .ValidateOnStart();

builder.Services.AddSingleton<TokenCredential>(
    new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));

builder.Services.AddHttpClient<QuotesApiForwarder>((sp, client) =>
{
    client.BaseAddress = sp.GetRequiredService<IOptions<QuotesApiOptions>>().Value.BaseUrl;
    client.Timeout = TimeSpan.FromSeconds(30);   // below the 45 s limit Static Web Apps puts on API calls
});

builder.Build().Run();
