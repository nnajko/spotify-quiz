namespace Api.Infrastructure;

/// <summary>
/// Conservative security headers for API responses (JSON only, never rendered as a page):
/// no MIME sniffing, no framing, no referrer, and no caching of personal responses by browsers or
/// proxies unless the endpoint sets its own Cache-Control.
/// </summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext httpContext)
    {
        httpContext.Response.OnStarting(() =>
        {
            var headers = httpContext.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Cross-Origin-Resource-Policy"] = "same-site";
            if (httpContext.Request.Headers.Authorization.Count > 0 && !headers.ContainsKey("Cache-Control"))
            {
                headers.CacheControl = "no-store";
            }

            return Task.CompletedTask;
        });

        return next(httpContext);
    }
}
