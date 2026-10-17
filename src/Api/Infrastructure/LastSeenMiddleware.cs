using System.Collections.Concurrent;

using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Api.Infrastructure;

/// <summary>
/// Updates <c>User.LastSeenAt</c> on authenticated requests with a 5-minute in-memory
/// debounce so we don't write to the database on every API call. The update runs after
/// the response completes (fire-and-forget) so it never blocks user-facing latency.
/// </summary>
internal sealed partial class LastSeenMiddleware(
    RequestDelegate next,
    IServiceScopeFactory scopeFactory,
    IUserPresence presence,
    ILogger<LastSeenMiddleware> logger
)
{
    private static readonly TimeSpan DebounceWindow = TimeSpan.FromMinutes(5);

    // Per-process memo of the last write per user. Bounded by active-user count; for an app
    // this size that's a few thousand entries max. On process restart the memo resets and
    // the next request from each user writes once.
    private static readonly ConcurrentDictionary<Guid, DateTimeOffset> LastWritePerUser = new();

    public async Task InvokeAsync(HttpContext httpContext)
    {
        await next(httpContext).ConfigureAwait(false);

        if (httpContext.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var subClaim = httpContext.User.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Sub)?.Value;
        if (!Guid.TryParse(subClaim, out var userId))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;

        // Undebounced, in-memory "is this user on the site right now" (used e.g. to decide
        // whether a finished quiz needs an email or the page's own notification is enough).
        presence.Touch(userId, now);

        if (LastWritePerUser.TryGetValue(userId, out var lastWrite) && now - lastWrite < DebounceWindow)
        {
            return;
        }

        // Reserve the slot up front so concurrent requests for the same user don't all
        // dispatch background writes.
        LastWritePerUser[userId] = now;

        // Fire-and-forget: open a fresh scope (the request's scope may have disposed) and
        // do the update via ExecuteUpdate to avoid loading the User entity.
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
                await db.Users
                    .Where(u => u.Id == userId)
                    .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastSeenAt, now))
                    .ConfigureAwait(false);
            }
#pragma warning disable CA1031 // Background side-effect — never let it crash the host.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogLastSeenUpdateFailed(logger, userId, ex);
                // Roll back the memo so the next request retries.
                LastWritePerUser.TryRemove(userId, out _);
            }
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to update LastSeenAt for user {userId}")]
    private static partial void LogLastSeenUpdateFailed(ILogger logger, Guid userId, Exception ex);
}
