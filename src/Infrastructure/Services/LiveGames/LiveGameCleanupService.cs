using Application.Features.LiveGames;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services.LiveGames;

/// <summary>Drops live games that have been idle for longer than <see cref="IdleTimeout"/>.</summary>
internal sealed partial class LiveGameCleanupService(
    ILiveGameStore store,
    ILogger<LiveGameCleanupService> logger
) : BackgroundService
{
    internal static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(4);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            var removed = store.RemoveIdle(DateTimeOffset.UtcNow - IdleTimeout);
            if (removed.Count > 0)
            {
                LogRemovedIdleGames(removed.Count);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removed {Count} idle live games")]
    private partial void LogRemovedIdleGames(int count);
}
