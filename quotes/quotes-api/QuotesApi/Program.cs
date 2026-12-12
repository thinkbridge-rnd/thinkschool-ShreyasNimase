using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Endpoints;
using QuotesApi.Extensions;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Secrets (e.g. the App Insights connection string) come from Key Vault, never from appsettings.
// Only when KeyVault:Uri is set (user-secrets / app settings), so tests and CI never call Azure.
// Locally DefaultAzureCredential uses `az login`; in Azure it would use the managed identity.
var keyVaultUri = builder.Configuration["KeyVault:Uri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri))
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());

// No static Log.Logger: it would be shared and frozen across the test hosts WebApplicationFactory starts.
// writeToProviders: also hand logs to the registered ILoggerProviders, so OpenTelemetry (App Insights) gets them.
builder.Services.AddSerilog((services, lc) => lc
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext(),
    writeToProviders: true);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddTelemetry(builder.Configuration);   // DI only: no static Sdk provider, tests start many hosts
builder.Services.AddResilientHttpClients(builder.Configuration);   // Entra metadata/JWKS client: retry, breaker, timeout
builder.Services.AddJwtAuth(builder.Configuration);
builder.Services.AddHealthChecks().AddDbContextCheck<QuoteDbContext>();   // healthy = the app can reach its database

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
    await db.Database.MigrateAsync();

    // Seed when a seed user is configured (user-secrets locally, env vars in Azure), not by environment:
    // Azure runs as Production. Tests run as "Testing" without user-secrets, so they never seed.
    if (!string.IsNullOrWhiteSpace(app.Configuration["SeedUser:Email"]))
        await UserSeeder.SeedAsync(db, app.Configuration, app.Logger);
}

app.UseCorrelationId();          // first, so every log line below carries the id
app.UseSerilogRequestLogging();  // one summary line per request
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();   // who are you? reads the Bearer token into HttpContext.User
app.UseAuthorization();    // are you allowed? enforces .RequireAuthorization()
app.MapAuthEndpoints();
app.MapQuoteEndpoints();
app.MapCollectionEndpoints();
app.MapHealthChecks("/health").AllowAnonymous();   // the fallback policy would 401 it; probes send no token

app.Run();