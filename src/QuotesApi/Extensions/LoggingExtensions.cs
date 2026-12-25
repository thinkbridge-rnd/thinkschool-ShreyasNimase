using Serilog;
using Serilog.Context;

namespace QuotesApi.Extensions;

public static class LoggingExtensions
{
    public static WebApplication UseCorrelationId(this WebApplication app)
    {
        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers["X-Correlation-ID"] = ctx.TraceIdentifier;
            // Not "TraceId": Serilog already has a built-in TraceId (the W3C trace id).
            using (LogContext.PushProperty("CorrelationId", ctx.TraceIdentifier))
                await next();   // awaited so the property isn't popped before async work ends
        });
        return app;
    }

    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder app) =>
        app.UseSerilogRequestLogging(o => o.EnrichDiagnosticContext = (log, http) =>
        {
            if (http.User.FindFirst("azp")?.Value is { } appId)
                log.Set("CallerAppId", appId);
        });
}
