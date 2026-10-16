using Application.Features.LiveGames;

namespace Application.Tests.Features.LiveGames;

internal static class LiveGameTestExtensions
{
    /// <summary>
    /// Starts the game and opens the first question at <paramref name="now"/>: Lobby → Ready,
    /// start the countdown, and skip it with Next, so timing assertions can use the same instant.
    /// </summary>
    public static void StartPlaying(this LiveGame game, DateTimeOffset now)
    {
        game.Start(now);
        game.Next(now);
        game.Next(now);
    }
}
