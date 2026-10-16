using Application.Features.LiveGames;

using Microsoft.AspNetCore.SignalR;

namespace Api.Features.LiveGames;

/// <summary>
/// Drives the server-side timers of running live games a few times per second: the 3-2-1
/// countdown before the first question, and the automatic reveal when a multiple-choice
/// question's answer window ends (see <see cref="LiveGame.AdvanceTimers"/>). Changed games are
/// broadcast to the host and players, exactly like a host action.
/// </summary>
internal sealed partial class LiveGameTimerService(
    ILiveGameStore store,
    IHubContext<GameHub> hubContext,
    TimeProvider timeProvider,
    ILogger<LiveGameTimerService> logger
) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            await TickAsync().ConfigureAwait(false);
        }
    }

    internal async Task TickAsync()
    {
        var now = timeProvider.GetUtcNow();
        foreach (var game in store.All())
        {
            try
            {
                if (game.AdvanceTimers(now))
                {
                    await GameHub.BroadcastAsync(hubContext.Clients, game).ConfigureAwait(false);
                }
            }
#pragma warning disable CA1031 // One game's failure must not stop the timers of the others
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogTimerFailed(ex, game.Code);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Live game timer failed for game {Code}")]
    private partial void LogTimerFailed(Exception exception, string code);
}
