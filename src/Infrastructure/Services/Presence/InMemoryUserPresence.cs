using System.Collections.Concurrent;

using Application.Common.Interfaces;

namespace Infrastructure.Services.Presence;

internal sealed class InMemoryUserPresence : IUserPresence
{
    // Entries older than this are dropped now and then so the map only holds recent users.
    private static readonly TimeSpan Retention = TimeSpan.FromHours(1);
    private const int PruneEvery = 1000;

    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _lastSeen = new();
    private int _touches;

    public void Touch(Guid userId, DateTimeOffset now)
    {
        _lastSeen[userId] = now;

        if (Interlocked.Increment(ref _touches) % PruneEvery == 0)
        {
            foreach (var (id, seen) in _lastSeen)
            {
                if (now - seen > Retention)
                {
                    _lastSeen.TryRemove(id, out _);
                }
            }
        }
    }

    public bool IsActive(Guid userId, DateTimeOffset now, TimeSpan window) =>
        _lastSeen.TryGetValue(userId, out var seen) && now - seen <= window;
}
