using Application.Features.RemoteControl;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services.LiveGames;

/// <summary>Drops remote control sessions idle for longer than <see cref="IdleTimeout"/> and stale pairing tokens.</summary>
internal sealed partial class RemoteSessionCleanupService(
    IRemoteSessionStore store,
    ILogger<RemoteSessionCleanupService> logger
) : BackgroundService
{
    internal static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(4);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            var now = DateTimeOffset.UtcNow;
            var removed = store.RemoveIdle(now - IdleTimeout, now);
            if (removed.Count > 0)
            {
                LogRemovedIdleSessions(removed.Count);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed {Count} idle remote control sessions")]
    private partial void LogRemovedIdleSessions(int count);
}
