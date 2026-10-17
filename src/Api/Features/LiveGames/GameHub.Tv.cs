using Api.Common.Extensions;

using Application.Features.LiveGames;
using Application.Features.TvDisplay;

using Microsoft.AspNetCore.SignalR;

using SharedKernel.Errors;

namespace Api.Features.LiveGames;

/// <summary>A TV's pairing code, plus the secret it keeps to resume after its browser sleeps.</summary>
public sealed record TvScreenInfo
{
    public required Guid ScreenId { get; init; }
    public required string Code { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public required string ScreenKey { get; init; }
}

/// <summary>A resumed TV: either paired (with the game's current screen) or showing a fresh code.</summary>
public sealed record TvResumeResult
{
    public LiveGameTvView? View { get; init; }
    public TvScreenInfo? Pairing { get; init; }
}

/// <summary>Whether the host's game has a TV, and whether that TV is connected right now.</summary>
public sealed record TvStatus
{
    public required bool Paired { get; init; }
    public required bool Connected { get; init; }
}

/// <summary>
/// "Visa på TV": a TV opens quizlas.se/tv without logging in and shows a short code; the host
/// enters it on their phone and the TV becomes a display-only screen for the host's game. The TV
/// connection gets the "tv" role, so every host and player method rejects it, and it only ever
/// receives <see cref="LiveGameTvView"/> (no host-only data, no answers before the reveal).
/// </summary>
public sealed partial class GameHub
{
    // Server → TV
    public const string TvStateMethod = "TvState";
    public const string TvPairedMethod = "TvPaired";
    public const string TvUnpairedMethod = "TvUnpaired";

    // Server → host
    public const string TvStatusMethod = "TvStatus";

    /// <summary>Server → TV: the host changed the volume (0–1).</summary>
    public const string TvVolumeMethod = "TvVolume";

    private const string TvRole = "tv";
    private const string TvScreenKey = "tvScreen";
    private const string TvOpenRateLimitKey = "tv-open";
    private const int TvOpensPerHour = 30;
    private const string TvPairRateLimitKey = "tv-pair";
    private const int TvPairsPerMinute = 10;

    // ──────────────────────────────────────────────
    // TV
    // ──────────────────────────────────────────────

    /// <summary>Registers this connection as a TV screen and returns its pairing code.</summary>
    public TvScreenInfo TvOpen()
    {
        if (TryGetTvScreen() is { } existing && existing.GameCode is null)
        {
            return ToTvInfo(ThrowIfFailure(tvScreens.IssueCode(existing.Id, Now)));
        }

        var ip = Context.GetHttpContext()?.GetClientIp() ?? "unknown";
        if (!rateLimitService.TryAcquire(TvOpenRateLimitKey, ip, TvOpensPerHour, windowMinutes: 60))
        {
            throw Error(TvErrors.RateLimited);
        }

        var pairing = tvScreens.Open(Context.ConnectionId, Now);
        BindTv(pairing.ScreenId);
        return ToTvInfo(pairing);
    }

    /// <summary>A fresh code for an unpaired TV (the old one expired or was shown too long).</summary>
    public TvScreenInfo TvRefreshCode()
    {
        var screen = RequireTvScreen();
        return ToTvInfo(ThrowIfFailure(tvScreens.IssueCode(screen.Id, Now)));
    }

    /// <summary>Re-attaches a TV after a reconnect or reload. Paired TVs get the game's current screen.</summary>
    public async Task<TvResumeResult> TvResume(Guid screenId, string screenKey)
    {
        var screen = tvScreens.Find(screenId);
        if (screen is null || !screen.IsScreenKey(screenKey))
        {
            throw Error(TvErrors.ScreenNotFound);
        }

        screen.Attach(Context.ConnectionId, Now);
        BindTv(screen.Id);

        if (screen.GameCode is { } code && store.Find(code) is { } game)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, TvGroup(code)).ConfigureAwait(false);
            await SendTvStatusAsync(game).ConfigureAwait(false);
            return new TvResumeResult { View = game.BuildTvView(Now) };
        }

        // The game is gone (ended or the server restarted): show a code again
        if (screen.GameCode is { } staleCode)
        {
            tvScreens.Unpair(staleCode, Now);
        }

        return new TvResumeResult { Pairing = ToTvInfo(ThrowIfFailure(tvScreens.IssueCode(screen.Id, Now))) };
    }

    // ──────────────────────────────────────────────
    // Host
    // ──────────────────────────────────────────────

    /// <summary>Pairs the TV showing <paramref name="code"/> with the host's game. Replaces an earlier TV.</summary>
    public async Task<TvStatus> HostPairTv(string code)
    {
        var game = RequireHostGame();
        var ip = Context.GetHttpContext()?.GetClientIp() ?? "unknown";
        if (!rateLimitService.TryAcquire(TvPairRateLimitKey, ip, TvPairsPerMinute, windowMinutes: 1))
        {
            throw Error(TvErrors.RateLimited);
        }

        var pairing = ThrowIfFailure(tvScreens.Pair(code, game.Code, Now));

        if (pairing.Replaced?.ConnectionId is { } replacedConnection)
        {
            await Groups.RemoveFromGroupAsync(replacedConnection, TvGroup(game.Code)).ConfigureAwait(false);
            await Clients.Client(replacedConnection).SendAsync(TvUnpairedMethod).ConfigureAwait(false);
        }

        if (pairing.Screen.ConnectionId is { } tvConnection)
        {
            await Groups.AddToGroupAsync(tvConnection, TvGroup(game.Code)).ConfigureAwait(false);
            await Clients.Client(tvConnection).SendAsync(TvPairedMethod, game.BuildTvView(Now)).ConfigureAwait(false);
        }

        LogTvPaired(game.Code);
        return await SendTvStatusAsync(game).ConfigureAwait(false);
    }

    /// <summary>Disconnects the game's TV; it goes back to showing a pairing code.</summary>
    public async Task<TvStatus> HostUnpairTv()
    {
        var game = RequireHostGame();
        if (tvScreens.Unpair(game.Code, Now)?.ConnectionId is { } tvConnection)
        {
            await Groups.RemoveFromGroupAsync(tvConnection, TvGroup(game.Code)).ConfigureAwait(false);
            await Clients.Client(tvConnection).SendAsync(TvUnpairedMethod).ConfigureAwait(false);
        }

        return await SendTvStatusAsync(game).ConfigureAwait(false);
    }

    public TvStatus HostGetTvStatus() => GetTvStatus(RequireHostGame().Code);

    /// <summary>
    /// Host: sets the volume of the paired TV (0–1) so it can be adjusted from the host's phone.
    /// Values outside the range are clamped; nothing happens when no TV is paired.
    /// </summary>
    public async Task HostSetTvVolume(double volume)
    {
        var game = RequireHostGame();
        var clamped = double.IsFinite(volume) ? Math.Clamp(volume, 0, 1) : 1;
        await Clients.Group(TvGroup(game.Code)).SendAsync(TvVolumeMethod, clamped).ConfigureAwait(false);
    }

    // ──────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────

    internal static string TvGroup(string code) => $"tv:{code}";

    private void BindTv(Guid screenId)
    {
        Context.Items[RoleKey] = TvRole;
        Context.Items[TvScreenKey] = screenId;
    }

    private TvScreen? TryGetTvScreen() =>
        Context.Items.TryGetValue(TvScreenKey, out var value) && value is Guid screenId
            ? tvScreens.Find(screenId)
            : null;

    private TvScreen RequireTvScreen()
    {
        var screen = TryGetTvScreen();
        if (screen is null || screen.ConnectionId != Context.ConnectionId)
        {
            throw Error(TvErrors.NotScreen);
        }

        return screen;
    }

    private TvStatus GetTvStatus(string gameCode) =>
        tvScreens.FindByGame(gameCode) is { } screen
            ? new TvStatus { Paired = true, Connected = screen.ConnectionId is not null }
            : new TvStatus { Paired = false, Connected = false };

    private async Task<TvStatus> SendTvStatusAsync(LiveGame game)
    {
        var status = GetTvStatus(game.Code);
        await Clients.Group(HostGroup(game.Code)).SendAsync(TvStatusMethod, status).ConfigureAwait(false);
        return status;
    }

    private async Task OnTvDisconnectedAsync()
    {
        if (TryGetTvScreen() is { } screen && screen.Detach(Context.ConnectionId, Now)
            && screen.GameCode is { } code && store.Find(code) is { } game)
        {
            await SendTvStatusAsync(game).ConfigureAwait(false);
        }
    }

    private static TvScreenInfo ToTvInfo(TvPairingCode pairing) => new()
    {
        ScreenId = pairing.ScreenId,
        Code = pairing.Code,
        ExpiresAt = pairing.ExpiresAt,
        ScreenKey = pairing.ScreenKey
    };

    [LoggerMessage(Level = LogLevel.Debug, Message = "TV paired with live game {Code}")]
    private partial void LogTvPaired(string code);
}
