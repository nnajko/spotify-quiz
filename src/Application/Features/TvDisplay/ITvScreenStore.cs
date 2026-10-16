using SharedKernel;

namespace Application.Features.TvDisplay;

/// <summary>A pairing code shown on a TV.</summary>
public sealed record TvPairingCode(Guid ScreenId, string Code, DateTimeOffset ExpiresAt, string ScreenKey);

/// <summary>A TV paired with a game; <paramref name="Replaced"/> is the game's previous TV, if any.</summary>
public sealed record TvPairing(TvScreen Screen, TvScreen? Replaced);

/// <summary>
/// Holds TV screens and their short pairing codes. In-memory (single API instance), like live
/// games and remote control sessions: after a restart the TV simply shows a new code.
/// </summary>
public interface ITvScreenStore
{
    /// <summary>Registers a TV connection and issues its first pairing code.</summary>
    TvPairingCode Open(string connectionId, DateTimeOffset now);

    TvScreen? Find(Guid screenId);

    /// <summary>Issues a fresh code for an unpaired TV; its previous code stops working.</summary>
    Result<TvPairingCode> IssueCode(Guid screenId, DateTimeOffset now);

    /// <summary>
    /// Consumes a code (single use) and pairs its TV with <paramref name="gameCode"/>. A game has
    /// at most one TV, so a TV already paired with the game is unpaired and returned as replaced.
    /// </summary>
    Result<TvPairing> Pair(string? code, string gameCode, DateTimeOffset now);

    /// <summary>The TV currently paired with a game, if any.</summary>
    TvScreen? FindByGame(string gameCode);

    /// <summary>Unpairs the game's TV (it goes back to showing a code). Returns the TV, if any.</summary>
    TvScreen? Unpair(string gameCode, DateTimeOffset now);

    /// <summary>Removes TVs idle since <paramref name="idleSince"/> and forgets stale codes.</summary>
    IReadOnlyList<TvScreen> RemoveIdle(DateTimeOffset idleSince, DateTimeOffset now);
}
