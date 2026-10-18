using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.PlaybackFailures;

/// <summary>
/// A browser couldn't play a song's preview clip (network, decode or unsupported-source errors;
/// never the autoplay policy). Counted per song, day, error type and source for the admin
/// overview. Anonymous and holds no personal data.
/// </summary>
public sealed record ReportSongPlaybackFailureCommand : ICommand
{
    /// <summary>The song, when the page knows it.</summary>
    public Guid? SongId { get; init; }

    /// <summary>
    /// The clip's address without its query string (signed preview links carry tokens there).
    /// Used to find the song when <see cref="SongId"/> is missing, and for the preview host.
    /// </summary>
    public string? PreviewUrl { get; init; }

    public required string ErrorType { get; init; }

    public required string Source { get; init; }

    /// <summary>Client IP address for rate limiting (set by the endpoint).</summary>
    public string? ClientIp { get; init; }
}

internal sealed partial class ReportSongPlaybackFailureCommandHandler(
    IApplicationDbContext context,
    IRateLimitService rateLimitService,
    TimeProvider timeProvider,
    ILogger<ReportSongPlaybackFailureCommandHandler> logger
) : ICommandHandler<ReportSongPlaybackFailureCommand>
{
    internal static readonly string[] ErrorTypes = ["network", "decode", "unsupported", "aborted", "stalled", "unknown"];
    internal static readonly string[] Sources = ["host", "tv", "solo", "daily", "quick", "party", "other"];

    internal const int MaxReportsPerHour = 60;
    private const int WindowMinutes = 60;

    public async Task<Result> Handle(ReportSongPlaybackFailureCommand command, CancellationToken cancellationToken = default)
    {
        if (!ErrorTypes.Contains(command.ErrorType) || !Sources.Contains(command.Source))
        {
            return Result.Failure(PlaybackFailureErrors.InvalidReport);
        }

        var preview = ParsePreviewUrl(command.PreviewUrl);
        if (command.PreviewUrl is not null && preview is null)
        {
            return Result.Failure(PlaybackFailureErrors.InvalidReport);
        }

        if (command.SongId is null && preview is null)
        {
            return Result.Failure(PlaybackFailureErrors.InvalidReport);
        }

        // A flood (or a broken page in a loop) is dropped silently: reports are best effort
        if (!string.IsNullOrEmpty(command.ClientIp)
            && !rateLimitService.TryAcquire("playback-failure", command.ClientIp, MaxReportsPerHour, WindowMinutes))
        {
            return Result.Success();
        }

        var songId = command.SongId ?? await FindSongByPreviewAsync(preview!, cancellationToken).ConfigureAwait(false);
        if (songId is not { } id || !await context.Songs.AnyAsync(s => s.Id == id, cancellationToken).ConfigureAwait(false))
        {
            return Result.Success();
        }

        // The same browser reporting the same song again within the hour adds nothing
        if (!string.IsNullOrEmpty(command.ClientIp)
            && !rateLimitService.TryAcquire("playback-failure-song", $"{command.ClientIp}|{id}", 1, WindowMinutes))
        {
            return Result.Success();
        }

        var now = timeProvider.GetUtcNow();
        var day = DateOnly.FromDateTime(now.UtcDateTime);
        var row = await context.SongPlaybackFailures
            .FirstOrDefaultAsync(f => f.SongId == id && f.Day == day && f.ErrorType == command.ErrorType && f.Source == command.Source, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            row = new SongPlaybackFailure { SongId = id, Day = day, ErrorType = command.ErrorType, Source = command.Source };
            context.SongPlaybackFailures.Add(row);
        }

        row.Count++;
        row.LastFailedAt = now;
        if (preview is not null)
        {
            row.PreviewHost = preview.Host;
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex)
        {
            // Two reports creating the same day's row at once: losing one count is fine
            LogSaveRaced(id, ex.Message);
        }

        return Result.Success();
    }

    /// <summary>http(s) only, query string and fragment removed. Null when unusable.</summary>
    internal static Uri? ParsePreviewUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 2000
            || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || uri.Host.Length > SongPlaybackFailure.MaxPreviewHostLength)
        {
            return null;
        }

        return new Uri(uri.GetLeftPart(UriPartial.Path));
    }

    private async Task<Guid?> FindSongByPreviewAsync(Uri preview, CancellationToken cancellationToken)
    {
        // Stored links may still carry their query string (signed Deezer links)
        var path = preview.AbsoluteUri;
        var withQuery = path + "?";
#pragma warning disable CA1310 // EF translates StartsWith(string) to SQL; a StringComparison overload isn't translatable
        return await context.Songs.AsNoTracking()
            .Where(s => s.PreviewUrl == path || (s.PreviewUrl != null && s.PreviewUrl.StartsWith(withQuery)))
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
#pragma warning restore CA1310
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Playback failure for song {SongId} not saved: {Reason}")]
    private partial void LogSaveRaced(Guid songId, string reason);
}
