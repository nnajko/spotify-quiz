using Serilog.Context;

namespace Api.Infrastructure;

internal sealed class RequestLogContextMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext httpContext)
    {
        using (LogContext.PushProperty("CorrelationId", httpContext.TraceIdentifier))
        {
            return next(httpContext);
        }
    }
}
