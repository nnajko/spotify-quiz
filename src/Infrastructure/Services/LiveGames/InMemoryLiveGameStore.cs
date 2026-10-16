using System.Collections.Concurrent;
using System.Security.Cryptography;

using Application.Features.LiveGames;

namespace Infrastructure.Services.LiveGames;

/// <summary>
/// Single-instance live game store. Games are lost on restart, which is acceptable for
/// party sessions; swap for a distributed store if the API is ever scaled out.
/// </summary>
internal sealed class InMemoryLiveGameStore : ILiveGameStore
{
    // No 0/O, 1/I/L - codes are read aloud and typed on phones
    private const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 6;
    private const int MaxCodeAttempts = 20;

    private readonly ConcurrentDictionary<string, LiveGame> _games = new(StringComparer.Ordinal);

    public LiveGame Create(Func<string, LiveGame> factory)
    {
        for (var attempt = 0; attempt < MaxCodeAttempts; attempt++)
        {
            var code = GenerateCode();
            if (_games.ContainsKey(code))
            {
                continue;
            }

            var game = factory(code);
            if (_games.TryAdd(code, game))
            {
                return game;
            }
        }

        throw new InvalidOperationException("Could not allocate a unique live game code.");
    }

    public LiveGame? Find(string? code)
    {
        var normalized = NormalizeCode(code);
        return normalized is not null && _games.TryGetValue(normalized, out var game) ? game : null;
    }

    public int CountActiveForHost(Guid hostUserId) =>
        _games.Values.Count(g => g.HostUserId == hostUserId && g.Phase != LiveGamePhase.Finished);

    public void Remove(string code) => _games.TryRemove(code, out _);

    public IReadOnlyList<LiveGame> All() => [.. _games.Values];

    public IReadOnlyList<LiveGame> RemoveIdle(DateTimeOffset idleSince)
    {
        var removed = new List<LiveGame>();
        foreach (var (code, game) in _games)
        {
            if (game.LastActivityAt < idleSince && _games.TryRemove(code, out var removedGame))
            {
                removed.Add(removedGame);
            }
        }

        return removed;
    }

    internal static string? NormalizeCode(string? code)
    {
        var trimmed = code?.Trim().ToUpperInvariant();
        return trimmed is { Length: CodeLength } && trimmed.All(CodeAlphabet.Contains) ? trimmed : null;
    }

    private static string GenerateCode() =>
        new(RandomNumberGenerator.GetItems<char>(CodeAlphabet, CodeLength));
}
