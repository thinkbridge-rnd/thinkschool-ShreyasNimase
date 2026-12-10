using Microsoft.EntityFrameworkCore;
using QuotesApi.Auth;
using QuotesApi.Data;
using QuotesApi.Endpoints;
using QuotesApi.Extensions;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
// No static Log.Logger: it would be shared and frozen across the test hosts WebApplicationFactory starts.
builder.Services.AddSerilog((services, lc) => lc
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddTelemetry(builder.Configuration);   // DI only: no static Sdk provider, tests start many hosts
builder.Services.AddJwtAuth(builder.Configuration);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<QuoteDbContext>();
    await db.Database.MigrateAsync();

    if (app.Environment.IsDevelopment())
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

app.Run();