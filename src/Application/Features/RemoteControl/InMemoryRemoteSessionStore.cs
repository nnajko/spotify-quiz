using System.Collections.Concurrent;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.RemoteControl;

/// <summary>
/// Single-instance store for remote control sessions and their pairing tokens. Sessions are
/// lost on restart, which is acceptable: the screen simply shows a new QR code.
/// </summary>
public sealed class InMemoryRemoteSessionStore : IRemoteSessionStore
{
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(5);

    // Used/expired tokens are remembered a while so pairing can say "used" or "expired"
    // instead of "not found", which gives the user better guidance.
    private static readonly TimeSpan TokenMemory = TimeSpan.FromHours(1);

    private readonly ConcurrentDictionary<Guid, RemoteSession> _sessions = new();
    private readonly ConcurrentDictionary<string, TokenEntry> _tokens = new(StringComparer.Ordinal);

    public RemotePairingToken Open(string screenConnectionId, DateTimeOffset now)
    {
        var session = new RemoteSession(Guid.NewGuid(), screenConnectionId, now);
        _sessions[session.Id] = session;
        return Issue(session, now);
    }

    public RemoteSession? Find(Guid sessionId) => _sessions.TryGetValue(sessionId, out var session) ? session : null;

    public Result<RemotePairingToken> IssueToken(Guid sessionId, DateTimeOffset now)
    {
        if (Find(sessionId) is not { } session)
        {
            return Result.Failure<RemotePairingToken>(RemoteControlErrors.SessionNotFound);
        }

        session.Touch(now);
        return Issue(session, now);
    }

    public Result<RemotePairing> Pair(string? token, string remoteConnectionId, DateTimeOffset now)
    {
        if (!RemoteSecrets.LooksValid(token) || !_tokens.TryGetValue(token!, out var entry))
        {
            return Result.Failure<RemotePairing>(RemoteControlErrors.TokenNotFound);
        }

        var consumed = entry.TryConsume(now);
        if (consumed.IsFailure)
        {
            return Result.Failure<RemotePairing>(consumed.ApplicationError);
        }

        if (Find(entry.SessionId) is not { } session)
        {
            return Result.Failure<RemotePairing>(RemoteControlErrors.SessionNotFound);
        }

        var remoteKey = session.AddRemote(remoteConnectionId, now);
        return new RemotePairing(session, remoteKey);
    }

    public void Remove(Guid sessionId)
    {
        _sessions.TryRemove(sessionId, out _);
        foreach (var (token, entry) in _tokens)
        {
            if (entry.SessionId == sessionId)
            {
                _tokens.TryRemove(token, out _);
            }
        }
    }

    public IReadOnlyList<RemoteSession> RemoveIdle(DateTimeOffset idleSince, DateTimeOffset now)
    {
        var removed = new List<RemoteSession>();
        foreach (var (id, session) in _sessions)
        {
            if (session.LastActivityAt < idleSince && _sessions.TryRemove(id, out var removedSession))
            {
                removed.Add(removedSession);
            }
        }

        foreach (var (token, entry) in _tokens)
        {
            if (entry.ExpiresAt + TokenMemory < now || !_sessions.ContainsKey(entry.SessionId))
            {
                _tokens.TryRemove(token, out _);
            }
        }

        return removed;
    }

    private RemotePairingToken Issue(RemoteSession session, DateTimeOffset now)
    {
        // Only one live token per session: refreshing invalidates the previous QR code
        foreach (var entry in _tokens.Values)
        {
            if (entry.SessionId == session.Id)
            {
                entry.Invalidate(now);
            }
        }

        var token = RemoteSecrets.Create();
        var expiresAt = now + TokenLifetime;
        _tokens[token] = new TokenEntry(session.Id, expiresAt);
        return new RemotePairingToken(session.Id, token, expiresAt, session.ScreenKey);
    }

    private sealed class TokenEntry(Guid sessionId, DateTimeOffset expiresAt)
    {
        private readonly Lock _lock = new();
        private bool _used;

        public Guid SessionId { get; } = sessionId;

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
                    return Result.Failure(RemoteControlErrors.TokenUsed);
                }

                if (now >= expiresAt)
                {
                    return Result.Failure(RemoteControlErrors.TokenExpired);
                }

                _used = true;
                return Result.Success();
            }
        }
    }
}
