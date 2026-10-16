namespace Application.Features.LiveGames;

/// <summary>
/// Holds running live games. The current implementation is in-memory (single API instance);
/// a distributed implementation (e.g. Redis + SignalR backplane) can replace it later.
/// </summary>
public interface ILiveGameStore
{
    /// <summary>Generates a free join code and stores the game created by <paramref name="factory"/>.</summary>
    LiveGame Create(Func<string, LiveGame> factory);

    LiveGame? Find(string? code);

    int CountActiveForHost(Guid hostUserId);

    void Remove(string code);

    /// <summary>A snapshot of all running games (for the server-side timers).</summary>
    IReadOnlyList<LiveGame> All();

    /// <summary>Removes games with no activity since <paramref name="idleSince"/>. Returns the removed games.</summary>
    IReadOnlyList<LiveGame> RemoveIdle(DateTimeOffset idleSince);
}
