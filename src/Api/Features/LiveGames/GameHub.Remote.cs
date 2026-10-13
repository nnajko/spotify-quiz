using Api.Common.Extensions;

using Application.Features.RemoteControl;

using Microsoft.AspNetCore.SignalR;

using SharedKernel.Errors;

namespace Api.Features.LiveGames;

public sealed record RemoteSessionInfo
{
    public required Guid SessionId { get; init; }
    public required string PairingToken { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>Secret the screen keeps to resume the session after reconnecting.</summary>
    public required string ScreenKey { get; init; }

    public required int RemoteCount { get; init; }
}

public sealed record RemotePairResult
{
    public required Guid SessionId { get; init; }

    /// <summary>Secret the remote keeps to resume after a reload or network drop.</summary>
    public required string RemoteKey { get; init; }

    public RemoteStatus? Status { get; init; }
    public required bool ScreenConnected { get; init; }
}

/// <summary>
/// Remote control relay: the host's phone sends commands to the host screen, and the screen
/// sends its status back. Works for one-screen and phone-mode hosting alike, so it needs no
/// login; the screen is identified by its connection, remotes by a single-use pairing token
/// shown as a QR code on the screen. Nothing here is ever sent to players.
/// </summary>
public sealed partial class GameHub
{
    // Server → screen
    public const string RemoteConnectedMethod = "RemoteConnected";
    public const string RemoteDisconnectedMethod = "RemoteDisconnected";
    public const string RemoteCommandMethod = "RemoteCommand";

    // Server → remote
    public const string RemoteStatusMethod = "RemoteStatus";
    public const string ScreenConnectedMethod = "ScreenConnected";
    public const string ScreenDisconnectedMethod = "ScreenDisconnected";
    public const string RemoteRevokedMethod = "RemoteRevoked";

    private const string ScreenSessionKey = "remoteScreenSession";
    private const string RemoteSessionKey = "remoteSession";
    private const string RemoteOpenRateLimitKey = "remote-open";
    private const int RemoteOpensPerHour = 20;
    private const string RemotePairRateLimitKey = "remote-pair";
    private const int RemotePairsPerMinute = 30;

    // ──────────────────────────────────────────────
    // Screen
    // ──────────────────────────────────────────────

    /// <summary>
    /// Opens a remote control session for this connection (or reuses its existing one) and
    /// returns a fresh pairing token for the QR code.
    /// </summary>
    public RemoteSessionInfo ScreenOpenRemote()
    {
        if (TryGetScreenSession() is { } existing)
        {
            return ToInfo(ThrowIfFailure(remoteSessions.IssueToken(existing.Id, Now)), existing);
        }

        var ip = Context.GetHttpContext()?.GetClientIp() ?? "unknown";
        if (!rateLimitService.TryAcquire(RemoteOpenRateLimitKey, ip, RemoteOpensPerHour, windowMinutes: 60))
        {
            throw Error(RemoteControlErrors.RateLimited);
        }

        var pairing = remoteSessions.Open(Context.ConnectionId, Now);
        Context.Items[ScreenSessionKey] = pairing.SessionId;
        var session = remoteSessions.Find(pairing.SessionId) ?? throw Error(RemoteControlErrors.SessionNotFound);
        return ToInfo(pairing, session);
    }

    /// <summary>Re-attaches the screen after a reconnect (new connection id), keeping paired remotes.</summary>
    public async Task<int> ScreenResume(Guid sessionId, string screenKey)
    {
        var session = remoteSessions.Find(sessionId);
        if (session is null || !session.IsScreenKey(screenKey))
        {
            throw Error(RemoteControlErrors.SessionNotFound);
        }

        session.AttachScreen(Context.ConnectionId, Now);
        Context.Items[ScreenSessionKey] = session.Id;
        await Clients.Group(RemoteGroup(session.Id)).SendAsync(ScreenConnectedMethod).ConfigureAwait(false);
        return session.ConnectedRemoteCount;
    }

    public RemoteSessionInfo ScreenRefreshPairingToken()
    {
        var session = RequireScreenSession();
        return ToInfo(ThrowIfFailure(remoteSessions.IssueToken(session.Id, Now)), session);
    }

    /// <summary>Unpairs all remotes; they must scan a new QR code to control the screen again.</summary>
    public async Task ScreenDisconnectRemotes()
    {
        var session = RequireScreenSession();
        foreach (var connectionId in session.RevokeRemotes(Now))
        {
            await Clients.Client(connectionId).SendAsync(RemoteRevokedMethod).ConfigureAwait(false);
            await Groups.RemoveFromGroupAsync(connectionId, RemoteGroup(session.Id)).ConfigureAwait(false);
        }

        await Clients.Caller.SendAsync(RemoteDisconnectedMethod, 0).ConfigureAwait(false);
    }

    public async Task ScreenStatus(RemoteStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        var session = RequireScreenSession();
        ThrowIfFailure(session.SetStatus(status, Now));
        await Clients.Group(RemoteGroup(session.Id)).SendAsync(RemoteStatusMethod, status).ConfigureAwait(false);
    }

    // ──────────────────────────────────────────────
    // Remote
    // ──────────────────────────────────────────────

    public async Task<RemotePairResult> RemotePair(string token)
    {
        EnsureRemotePairAllowed();
        var pairing = ThrowIfFailure(remoteSessions.Pair(token, Context.ConnectionId, Now));
        var session = pairing.Session;

        await BindRemoteAsync(session).ConfigureAwait(false);
        return new RemotePairResult
        {
            SessionId = session.Id,
            RemoteKey = pairing.RemoteKey,
            Status = session.LastStatus,
            ScreenConnected = session.ScreenConnectionId is not null
        };
    }

    /// <summary>Re-attaches a paired remote after a reload or network drop.</summary>
    public async Task<RemotePairResult> RemoteResume(Guid sessionId, string remoteKey)
    {
        EnsureRemotePairAllowed();
        var session = remoteSessions.Find(sessionId);
        if (session is null || !session.ResumeRemote(remoteKey, Context.ConnectionId, Now))
        {
            throw Error(RemoteControlErrors.NotPaired);
        }

        await BindRemoteAsync(session).ConfigureAwait(false);
        return new RemotePairResult
        {
            SessionId = session.Id,
            RemoteKey = remoteKey,
            Status = session.LastStatus,
            ScreenConnected = session.ScreenConnectionId is not null
        };
    }

    public async Task RemoteCommand(string command)
    {
        if (!Context.Items.TryGetValue(RemoteSessionKey, out var value) || value is not Guid sessionId
            || remoteSessions.Find(sessionId) is not { } session
            || !session.IsRemote(Context.ConnectionId))
        {
            throw Error(RemoteControlErrors.NotPaired);
        }

        if (!RemoteCommands.IsAllowed(command))
        {
            throw Error(RemoteControlErrors.InvalidCommand);
        }

        session.Touch(Now);
        if (session.ScreenConnectionId is { } screen)
        {
            await Clients.Client(screen).SendAsync(RemoteCommandMethod, command).ConfigureAwait(false);
        }
    }

    // ──────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────

    internal static string RemoteGroup(Guid sessionId) => $"remote:{sessionId:N}";

    private async Task BindRemoteAsync(RemoteSession session)
    {
        Context.Items[RemoteSessionKey] = session.Id;
        await Groups.AddToGroupAsync(Context.ConnectionId, RemoteGroup(session.Id)).ConfigureAwait(false);
        if (session.ScreenConnectionId is { } screen)
        {
            await Clients.Client(screen).SendAsync(RemoteConnectedMethod, session.ConnectedRemoteCount)
                .ConfigureAwait(false);
        }
    }

    private async Task OnRemoteControlDisconnectedAsync()
    {
        if (TryGetScreenSession() is { } screenSession && screenSession.DetachScreen(Context.ConnectionId, Now))
        {
            // Keep the session so the screen can resume after a reconnect; idle cleanup removes it otherwise
            await Clients.Group(RemoteGroup(screenSession.Id)).SendAsync(ScreenDisconnectedMethod).ConfigureAwait(false);
        }

        if (Context.Items.TryGetValue(RemoteSessionKey, out var value) && value is Guid sessionId
            && remoteSessions.Find(sessionId) is { } session
            && session.DetachRemote(Context.ConnectionId, Now)
            && session.ScreenConnectionId is { } screen)
        {
            await Clients.Client(screen).SendAsync(RemoteDisconnectedMethod, session.ConnectedRemoteCount)
                .ConfigureAwait(false);
        }
    }

    private RemoteSession? TryGetScreenSession() =>
        Context.Items.TryGetValue(ScreenSessionKey, out var value) && value is Guid sessionId
            ? remoteSessions.Find(sessionId)
            : null;

    private RemoteSession RequireScreenSession()
    {
        var session = TryGetScreenSession();
        if (session is null || !session.IsScreen(Context.ConnectionId))
        {
            throw Error(RemoteControlErrors.NotScreen);
        }

        return session;
    }

    private void EnsureRemotePairAllowed()
    {
        var ip = Context.GetHttpContext()?.GetClientIp() ?? "unknown";
        if (!rateLimitService.TryAcquire(RemotePairRateLimitKey, ip, RemotePairsPerMinute, windowMinutes: 1))
        {
            throw Error(RemoteControlErrors.RateLimited);
        }
    }

    private static RemoteSessionInfo ToInfo(RemotePairingToken pairing, RemoteSession session) => new()
    {
        SessionId = pairing.SessionId,
        PairingToken = pairing.Token,
        ExpiresAt = pairing.ExpiresAt,
        ScreenKey = pairing.ScreenKey,
        RemoteCount = session.ConnectedRemoteCount
    };

    private static T ThrowIfFailure<T>(SharedKernel.Result<T> result) =>
        result.IsFailure ? throw Error(result.ApplicationError) : result.Value;
}
