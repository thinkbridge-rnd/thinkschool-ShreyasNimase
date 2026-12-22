using Azure.Identity;
using Microsoft.EntityFrameworkCore;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Endpoints;
using QuotesApi.Extensions;
using QuotesApi.Time;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Only when KeyVault:Uri is set, so tests and CI never call Azure.
var keyVaultUri = builder.Configuration["KeyVault:Uri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri))
    builder.Configuration.AddAzureKeyVault(new Uri(keyVaultUri), new DefaultAzureCredential());

// No static Log.Logger: it would be frozen across the test hosts WebApplicationFactory starts.
builder.Services.AddSerilog((services, lc) => lc
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext(),
    writeToProviders: true);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddTelemetry(builder.Configuration);
builder.Services.AddResilientHttpClients(builder.Configuration);
builder.Services.AddJwtAuth(builder.Configuration);
builder.Services.AddHealthChecks().AddDbContextCheck<QuoteDbContext>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
    await db.Database.MigrateAsync();

    // Seed by configuration, not environment: Azure runs as Production and tests never set a seed user.
    if (!string.IsNullOrWhiteSpace(app.Configuration["SeedUser:Email"]))
        await UserSeeder.SeedAsync(db, app.Configuration, app.Logger,
            scope.ServiceProvider.GetRequiredService<IClock>());
}

app.UseCorrelationId();   // first, so every log line carries the id
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.MapAuthEndpoints();
app.MapQuoteEndpoints();
app.MapCollectionEndpoints();
app.MapHealthChecks("/health").AllowAnonymous();   // probes send no token

app.Run();
