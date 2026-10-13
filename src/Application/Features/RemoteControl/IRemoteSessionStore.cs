using SharedKernel;

namespace Application.Features.RemoteControl;

public sealed record RemotePairingToken(Guid SessionId, string Token, DateTimeOffset ExpiresAt, string ScreenKey);

public sealed record RemotePairing(RemoteSession Session, string RemoteKey);

/// <summary>
/// Holds remote control sessions. In-memory (single API instance), like live games; a
/// distributed implementation can replace it if the API is ever scaled out.
/// </summary>
public interface IRemoteSessionStore
{
    /// <summary>Creates a session for a screen connection and issues its first pairing token.</summary>
    RemotePairingToken Open(string screenConnectionId, DateTimeOffset now);

    RemoteSession? Find(Guid sessionId);

    /// <summary>Issues a fresh pairing token; any earlier unused token for the session stops working.</summary>
    Result<RemotePairingToken> IssueToken(Guid sessionId, DateTimeOffset now);

    /// <summary>Consumes a pairing token (single use) and pairs the connection as a remote.</summary>
    Result<RemotePairing> Pair(string? token, string remoteConnectionId, DateTimeOffset now);

    void Remove(Guid sessionId);

    /// <summary>Removes sessions idle since <paramref name="idleSince"/> and forgets stale tokens.</summary>
    IReadOnlyList<RemoteSession> RemoveIdle(DateTimeOffset idleSince, DateTimeOffset now);
}
