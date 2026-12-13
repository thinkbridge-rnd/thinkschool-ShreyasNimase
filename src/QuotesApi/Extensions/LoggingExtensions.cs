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
                await next();   // await inside using: `return next()` would pop the property before async work ends
        });
        return app;
    }
}
