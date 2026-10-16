using Application.Features.TvDisplay;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services.LiveGames;

/// <summary>Drops TV screens idle for longer than <see cref="IdleTimeout"/> and stale pairing codes.</summary>
internal sealed partial class TvScreenCleanupService(
    ITvScreenStore store,
    ILogger<TvScreenCleanupService> logger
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
                LogRemovedIdleScreens(removed.Count);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed {Count} idle TV screens")]
    private partial void LogRemovedIdleScreens(int count);
}
