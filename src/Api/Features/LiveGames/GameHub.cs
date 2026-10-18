using Api.Common.Extensions;

using Application.Common.Interfaces;
using Application.Features.LiveGames;
using Application.Features.RemoteControl;
using Application.Features.TvDisplay;

using Microsoft.AspNetCore.SignalR;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.LiveGames;

public sealed record LiveGameJoinResult
{
    public required Guid PlayerId { get; init; }
    public required string PlayerKey { get; init; }
    public required LiveGamePlayerView View { get; init; }
}

/// <summary>
/// Real-time channel for phone multiplayer. Anonymous by design: the host proves control with
/// the HostKey returned by POST /api/live-games (which requires login), players with the
/// per-player key returned by <see cref="Join"/>. Errors are thrown as <see cref="HubException"/>
/// whose message is the ApplicationError code, so clients can translate them.
/// </summary>
public sealed partial class GameHub(
    ILiveGameStore store,
    IRemoteSessionStore remoteSessions,
    ITvScreenStore tvScreens,
    IRateLimitService rateLimitService,
    ILogger<GameHub> logger
) : Hub
{
    public const string Path = "/hubs/game";

    // Server → client method names
    public const string HostStateMethod = "HostState";
    public const string PlayerStateMethod = "PlayerState";
    public const string KickedMethod = "Kicked";

    private const string RoleKey = "role";
    private const string CodeKey = "code";
    private const string PlayerIdKey = "playerId";
    private const string HostRole = "host";
    private const string PlayerRole = "player";

    private const string JoinRateLimitKey = "live-game-join";

    // A whole party usually shares one public IP (same Wi-Fi), so keep this generous
    private const int JoinAttemptsPerMinute = 120;

    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    // ──────────────────────────────────────────────
    // Host
    // ──────────────────────────────────────────────

    public async Task<LiveGameHostView> HostConnect(string code, string hostKey)
    {
        var game = store.Find(code) ?? throw Error(LiveGameErrors.NotFound);
        if (!game.IsHostKey(hostKey))
        {
            throw Error(LiveGameErrors.NotAuthorized);
        }

        Context.Items[RoleKey] = HostRole;
        Context.Items[CodeKey] = game.Code;
        await Groups.AddToGroupAsync(Context.ConnectionId, HostGroup(game.Code)).ConfigureAwait(false);
        return game.BuildHostView();
    }

    public Task Start() => HostActionAsync(game => game.Start(Now));

    public Task Next() => HostActionAsync(game => game.Next(Now));

    public Task Previous() => HostActionAsync(game => game.Previous(Now));

    public Task Reveal() => HostActionAsync(game => game.Reveal(Now));

    public Task ShowScoreboard() => HostActionAsync(game => game.ShowScoreboard(Now));

    public Task HostPause() => HostActionAsync(game => game.Pause(Now));

    public Task HostResume() => HostActionAsync(game => game.Resume(Now));

    public Task Finish() => HostActionAsync(game =>
    {
        game.Finish(Now);
        return Result.Success();
    });

    public Task AdjustPlayerScore(Guid playerId, int delta) =>
        HostActionAsync(game => game.AdjustPlayerScore(playerId, delta, Now));

    public Task AdjustTeamScore(string team, int delta) =>
        HostActionAsync(game => game.AdjustTeamScore(team, delta, Now));

    public async Task Kick(Guid playerId)
    {
        var game = RequireHostGame();
        var result = game.KickPlayer(playerId, Now);
        ThrowIfFailure(result);

        if (result.Value is { } kickedConnectionId)
        {
            await Clients.Client(kickedConnectionId).SendAsync(KickedMethod).ConfigureAwait(false);
        }

        await BroadcastAsync(game).ConfigureAwait(false);
    }

    // ──────────────────────────────────────────────
    // Players
    // ──────────────────────────────────────────────

    public async Task<LiveGameJoinResult> Join(string code, string nickname, string? team)
    {
        EnsureJoinAllowed();
        var game = store.Find(code) ?? throw Error(LiveGameErrors.NotFound);

        var result = game.AddPlayer(nickname, team, Now);
        ThrowIfFailure(result);
        var player = result.Value;

        BindPlayer(game, player.Id);
        LogPlayerJoined(game.Code, game.PlayerCount);
        await BroadcastAsync(game).ConfigureAwait(false);

        return new LiveGameJoinResult
        {
            PlayerId = player.Id,
            PlayerKey = player.Key,
            View = game.BuildPlayerView(player.Id) ?? throw Error(LiveGameErrors.PlayerNotFound)
        };
    }

    /// <summary>Reconnects a player after a page reload or network drop.</summary>
    public async Task<LiveGamePlayerView> Rejoin(string code, Guid playerId, string playerKey)
    {
        EnsureJoinAllowed();
        var game = store.Find(code) ?? throw Error(LiveGameErrors.NotFound);
        var player = game.FindPlayer(playerId, playerKey) ?? throw Error(LiveGameErrors.PlayerNotFound);

        BindPlayer(game, player.Id);
        await SendHostStateAsync(game).ConfigureAwait(false);
        return game.BuildPlayerView(player.Id) ?? throw Error(LiveGameErrors.PlayerNotFound);
    }

    /// <summary>Kept for clients loaded before the year step existed.</summary>
    public Task SubmitAnswer(string? artist, string? answer) => SubmitAnswerWithYear(artist, answer, null);

    public async Task SubmitAnswerWithYear(string? artist, string? answer, int? year)
    {
        var (game, playerId) = RequirePlayer();
        ThrowIfFailure(game.SubmitAnswer(playerId, artist, answer, year, Now));
        await SendHostStateAsync(game).ConfigureAwait(false);
        await SendPlayerStateAsync(game, playerId, Context.ConnectionId).ConfigureAwait(false);
    }

    /// <summary>Multiple choice (party and trivia): locks in option 0–3 for the open question.</summary>
    public async Task SubmitChoice(int option)
    {
        var (game, playerId) = RequirePlayer();
        ThrowIfFailure(game.SubmitChoice(playerId, option, Now));
        await SendHostStateAsync(game).ConfigureAwait(false);
        await SendPlayerStateAsync(game, playerId, Context.ConnectionId).ConfigureAwait(false);
    }

    public async Task SubmitDecisiveAnswer(string? answer)
    {
        var (game, playerId) = RequirePlayer();
        ThrowIfFailure(game.SubmitDecisiveAnswer(playerId, answer, Now));
        await SendHostStateAsync(game).ConfigureAwait(false);
        await SendPlayerStateAsync(game, playerId, Context.ConnectionId).ConfigureAwait(false);
    }

    /// <summary>The player's page was hidden (other tab or app, home screen, locked screen).</summary>
    public async Task ReportPageHidden()
    {
        var (game, playerId) = RequirePlayer();
        ThrowIfFailure(game.ReportPageHidden(playerId, Now));
        await SendHostStateAsync(game).ConfigureAwait(false);
    }

    /// <summary>The player's page is visible again; <paramref name="awaySeconds"/> is the phone's own measurement.</summary>
    public async Task ReportPageVisible(double? awaySeconds)
    {
        var (game, playerId) = RequirePlayer();
        ThrowIfFailure(game.ReportPageVisible(playerId, awaySeconds, Now));
        await SendHostStateAsync(game).ConfigureAwait(false);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.TryGetValue(RoleKey, out var role) && Equals(role, PlayerRole)
            && Context.Items[CodeKey] is string code
            && Context.Items[PlayerIdKey] is Guid playerId
            && store.Find(code) is { } game
            && game.DisconnectPlayer(playerId, Context.ConnectionId, Now))
        {
            await SendHostStateAsync(game).ConfigureAwait(false);
        }

        await OnRemoteControlDisconnectedAsync().ConfigureAwait(false);
        await OnTvDisconnectedAsync().ConfigureAwait(false);
        await base.OnDisconnectedAsync(exception).ConfigureAwait(false);
    }

    // ──────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────

    internal static string HostGroup(string code) => $"host:{code}";

    private async Task HostActionAsync(Func<LiveGame, Result> action)
    {
        var game = RequireHostGame();
        ThrowIfFailure(action(game));
        await BroadcastAsync(game).ConfigureAwait(false);
    }

    private LiveGame RequireHostGame()
    {
        if (!Context.Items.TryGetValue(RoleKey, out var role) || !Equals(role, HostRole)
            || Context.Items[CodeKey] is not string code)
        {
            throw Error(LiveGameErrors.NotAuthorized);
        }

        return store.Find(code) ?? throw Error(LiveGameErrors.NotFound);
    }

    private (LiveGame Game, Guid PlayerId) RequirePlayer()
    {
        if (!Context.Items.TryGetValue(RoleKey, out var role) || !Equals(role, PlayerRole)
            || Context.Items[CodeKey] is not string code
            || Context.Items[PlayerIdKey] is not Guid playerId)
        {
            throw Error(LiveGameErrors.PlayerNotFound);
        }

        var game = store.Find(code) ?? throw Error(LiveGameErrors.NotFound);
        return (game, playerId);
    }

    private void BindPlayer(LiveGame game, Guid playerId)
    {
        Context.Items[RoleKey] = PlayerRole;
        Context.Items[CodeKey] = game.Code;
        Context.Items[PlayerIdKey] = playerId;
        game.SetPlayerConnection(playerId, Context.ConnectionId, Now);
    }

    private void EnsureJoinAllowed()
    {
        var ip = Context.GetHttpContext()?.GetClientIp() ?? "unknown";
        if (!rateLimitService.TryAcquire(JoinRateLimitKey, ip, JoinAttemptsPerMinute, windowMinutes: 1))
        {
            throw Error(LiveGameErrors.RateLimited);
        }
    }

    /// <summary>Sends the host its view and every connected player their own view.</summary>
    private Task BroadcastAsync(LiveGame game) => BroadcastAsync(Clients, game);

    /// <summary>
    /// Sends the host its view and every connected player their own view. Static so the
    /// server-side timers (<see cref="LiveGameTimerService"/>) can broadcast through IHubContext.
    /// </summary>
    internal static async Task BroadcastAsync(IHubClients<IClientProxy> clients, LiveGame game)
    {
        await SendHostStateAsync(clients, game).ConfigureAwait(false);
        foreach (var (playerId, connectionId) in game.GetPlayerConnections())
        {
            await SendPlayerStateAsync(clients, game, playerId, connectionId).ConfigureAwait(false);
        }
    }

    private Task SendHostStateAsync(LiveGame game) => SendHostStateAsync(Clients, game);

    /// <summary>The host's view, plus the shared screen for a paired TV (display-only, no host data).</summary>
    private static async Task SendHostStateAsync(IHubClients<IClientProxy> clients, LiveGame game)
    {
        await clients.Group(HostGroup(game.Code)).SendAsync(HostStateMethod, game.BuildHostView()).ConfigureAwait(false);
        await clients.Group(TvGroup(game.Code)).SendAsync(TvStateMethod, game.BuildTvView(Now)).ConfigureAwait(false);
    }

    private Task SendPlayerStateAsync(LiveGame game, Guid playerId, string connectionId) =>
        SendPlayerStateAsync(Clients, game, playerId, connectionId);

    private static Task SendPlayerStateAsync(IHubClients<IClientProxy> clients, LiveGame game, Guid playerId, string connectionId)
    {
        var view = game.BuildPlayerView(playerId);
        return view is null
            ? Task.CompletedTask
            : clients.Client(connectionId).SendAsync(PlayerStateMethod, view);
    }

    private static void ThrowIfFailure(Result result)
    {
        if (result.IsFailure)
        {
            throw Error(result.ApplicationError);
        }
    }

    private static HubException Error(ApplicationError error) => new(error.Code);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Player joined live game {Code} ({PlayerCount} players)")]
    private partial void LogPlayerJoined(string code, int playerCount);
}
