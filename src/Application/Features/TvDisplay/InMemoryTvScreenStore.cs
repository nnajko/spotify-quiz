using System.Collections.Concurrent;
using System.Security.Cryptography;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.TvDisplay;

/// <summary>Single-instance store for TV screens, their pairing codes and which game each TV shows.</summary>
public sealed class InMemoryTvScreenStore : ITvScreenStore
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);

    /// <summary>Same alphabet as join codes: no 0/O or 1/I/L, so a code can be typed from across the room.</summary>
    public const string CodeAlphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    public const int CodeLength = 6;

    // Used/expired codes are remembered a while so pairing can say "used" or "expired" instead of "not found".
    private static readonly TimeSpan CodeMemory = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<Guid, TvScreen> _screens = new();
    private readonly ConcurrentDictionary<string, CodeEntry> _codes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Guid> _screenByGame = new(StringComparer.Ordinal);
    private readonly Lock _pairLock = new();

    public TvPairingCode Open(string connectionId, DateTimeOffset now)
    {
        var screen = new TvScreen(Guid.NewGuid(), connectionId, now);
        _screens[screen.Id] = screen;
        return Issue(screen, now);
    }

    public TvScreen? Find(Guid screenId) => _screens.TryGetValue(screenId, out var screen) ? screen : null;

    public Result<TvPairingCode> IssueCode(Guid screenId, DateTimeOffset now)
    {
        if (Find(screenId) is not { } screen)
        {
            return Result.Failure<TvPairingCode>(TvErrors.ScreenNotFound);
        }

        screen.Touch(now);
        return Issue(screen, now);
    }

    public Result<TvPairing> Pair(string? code, string gameCode, DateTimeOffset now)
    {
        var normalized = Normalize(code);
        if (normalized is null || !_codes.TryGetValue(normalized, out var entry))
        {
            return Result.Failure<TvPairing>(TvErrors.CodeNotFound);
        }

        var consumed = entry.TryConsume(now);
        if (consumed.IsFailure)
        {
            return Result.Failure<TvPairing>(consumed.ApplicationError);
        }

        if (Find(entry.ScreenId) is not { } screen)
        {
            return Result.Failure<TvPairing>(TvErrors.ScreenNotFound);
        }

        lock (_pairLock)
        {
            // A TV shows one game: leave any game it showed before
            if (screen.GameCode is { } previousGame && previousGame != gameCode)
            {
                _screenByGame.TryRemove(previousGame, out _);
            }

            TvScreen? replaced = null;
            if (_screenByGame.TryGetValue(gameCode, out var existingId) && existingId != screen.Id
                && Find(existingId) is { } existing)
            {
                existing.Unpair(now);
                replaced = existing;
            }

            screen.PairWith(gameCode, now);
            _screenByGame[gameCode] = screen.Id;
            return new TvPairing(screen, replaced);
        }
    }

    public TvScreen? FindByGame(string gameCode) =>
        _screenByGame.TryGetValue(gameCode, out var id) && Find(id) is { } screen && screen.GameCode == gameCode
            ? screen
            : null;

    public TvScreen? Unpair(string gameCode, DateTimeOffset now)
    {
        lock (_pairLock)
        {
            if (!_screenByGame.TryRemove(gameCode, out var id) || Find(id) is not { } screen)
            {
                return null;
            }

            screen.Unpair(now);
            return screen;
        }
    }

    public IReadOnlyList<TvScreen> RemoveIdle(DateTimeOffset idleSince, DateTimeOffset now)
    {
        var removed = new List<TvScreen>();
        foreach (var (id, screen) in _screens)
        {
            if (screen.LastActivityAt < idleSince && _screens.TryRemove(id, out var removedScreen))
            {
                removed.Add(removedScreen);
            }
        }

        foreach (var (game, id) in _screenByGame)
        {
            if (!_screens.ContainsKey(id))
            {
                _screenByGame.TryRemove(game, out _);
            }
        }

        foreach (var (code, entry) in _codes)
        {
            if (entry.ExpiresAt + CodeMemory < now || !_screens.ContainsKey(entry.ScreenId))
            {
                _codes.TryRemove(code, out _);
            }
        }

        return removed;
    }

    /// <summary>Uppercases and strips spaces; null unless it is a well-formed code.</summary>
    public static string? Normalize(string? code)
    {
        var trimmed = code?.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        return trimmed is { Length: CodeLength } && trimmed.All(CodeAlphabet.Contains) ? trimmed : null;
    }

    private TvPairingCode Issue(TvScreen screen, DateTimeOffset now)
    {
        // Only one live code per TV: refreshing invalidates the previous one
        foreach (var entry in _codes.Values)
        {
            if (entry.ScreenId == screen.Id)
            {
                entry.Invalidate(now);
            }
        }

        string code;
        do
        {
            code = new string(RandomNumberGenerator.GetItems<char>(CodeAlphabet, CodeLength));
        }
        while (_codes.TryGetValue(code, out var taken) && taken.ExpiresAt + CodeMemory >= now);

        var expiresAt = now + CodeLifetime;
        _codes[code] = new CodeEntry(screen.Id, expiresAt);
        return new TvPairingCode(screen.Id, code, expiresAt, screen.ScreenKey);
    }

    private sealed class CodeEntry(Guid screenId, DateTimeOffset expiresAt)
    {
        private readonly Lock _lock = new();
        private bool _used;

        public Guid ScreenId { get; } = screenId;

        public DateTimeOffset ExpiresAt
        {
            get { lock (_lock) { return expiresAt; } }
        }

        public void Invalidate(DateTimeOffset now)
        {
            lock (_lock)
            {
                if (!_used && expiresAt > now)
                {
                    expiresAt = now;
                }
            }
        }

        public Result TryConsume(DateTimeOffset now)
        {
            lock (_lock)
            {
                if (_used)
                {
                    return Result.Failure(TvErrors.CodeUsed);
                }

                if (now >= expiresAt)
                {
                    return Result.Failure(TvErrors.CodeExpired);
                }

                _used = true;
                return Result.Success();
            }
        }
    }
}
