namespace Api.Common.Extensions;

internal static class HttpContextExtensions
{
    /// <summary>
    /// Gets the client IP address. Behind nginx, <c>UseForwardedHeaders</c> has already replaced
    /// RemoteIpAddress with the address nginx reported, so X-Forwarded-For must not be read here
    /// (clients can put anything in it).
    /// </summary>
    public static string GetClientIp(this HttpContext httpContext) =>
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
