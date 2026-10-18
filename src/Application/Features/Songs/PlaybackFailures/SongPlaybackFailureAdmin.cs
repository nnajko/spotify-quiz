using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.PlaybackFailures;

public sealed record SongPlaybackFailureDto
{
    public required Guid SongId { get; init; }
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required int Failures { get; init; }
    public required DateTimeOffset LastFailedAt { get; init; }

    /// <summary>Failures per error type in the period (network, decode, unsupported, …).</summary>
    public required IReadOnlyDictionary<string, int> ErrorTypes { get; init; }

    /// <summary>Failures per place it was played (host, tv, solo, …).</summary>
    public required IReadOnlyDictionary<string, int> Sources { get; init; }

    /// <summary>Hosts the failing clips were loaded from.</summary>
    public required IReadOnlyList<string> FailedHosts { get; init; }

    /// <summary>The host of the song's current preview link, or null when it has none.</summary>
    public string? CurrentPreviewHost { get; init; }

    public required bool HasPreview { get; init; }
    public required int QuizCount { get; init; }
}

public sealed record SongPlaybackFailuresPage
{
    public required IReadOnlyList<SongPlaybackFailureDto> Items { get; init; }
    public required int TotalCount { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
}

/// <summary>Songs whose clips failed to play in the last 7 or 30 days, most failures first.</summary>
public sealed record GetSongPlaybackFailuresQuery : IQuery<SongPlaybackFailuresPage>
{
    public int Days { get; init; } = 7;
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}

internal sealed class GetSongPlaybackFailuresQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    TimeProvider timeProvider
) : IQueryHandler<GetSongPlaybackFailuresQuery, SongPlaybackFailuresPage>
{
    public async Task<Result<SongPlaybackFailuresPage>> Handle(GetSongPlaybackFailuresQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<SongPlaybackFailuresPage>(UserErrors.NotAuthorized);
        }

        if (query.Days is not (7 or 30))
        {
            return Result.Failure<SongPlaybackFailuresPage>(PlaybackFailureErrors.InvalidDays);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var since = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime).AddDays(1 - query.Days);

        var recent = context.SongPlaybackFailures.AsNoTracking().Where(f => f.Day >= since);
        var totals = recent
            .GroupBy(f => f.SongId)
            .Select(g => new { SongId = g.Key, Failures = g.Sum(f => f.Count), LastFailedAt = g.Max(f => f.LastFailedAt) });

        var totalCount = await totals.CountAsync(cancellationToken).ConfigureAwait(false);
        var pageRows = await totals
            .OrderByDescending(t => t.Failures)
            .ThenByDescending(t => t.LastFailedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var ids = pageRows.Select(r => r.SongId).ToList();
        var details = await recent
            .Where(f => ids.Contains(f.SongId))
            .Select(f => new { f.SongId, f.ErrorType, f.Source, f.PreviewHost, f.Count })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var songs = await context.Songs.AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .Select(s => new { s.Id, s.Title, s.Artist, s.PreviewUrl })
            .ToDictionaryAsync(s => s.Id, cancellationToken)
            .ConfigureAwait(false);
        var quizCounts = await SongQuizzes.CountBySongAsync(context, ids, cancellationToken).ConfigureAwait(false);

        var items = pageRows
            .Where(r => songs.ContainsKey(r.SongId))
            .Select(r =>
            {
                var song = songs[r.SongId];
                var rows = details.Where(d => d.SongId == r.SongId).ToList();
                return new SongPlaybackFailureDto
                {
                    SongId = r.SongId,
                    Title = song.Title,
                    Artist = song.Artist,
                    Failures = r.Failures,
                    LastFailedAt = r.LastFailedAt,
                    ErrorTypes = rows.GroupBy(d => d.ErrorType).ToDictionary(g => g.Key, g => g.Sum(d => d.Count)),
                    Sources = rows.GroupBy(d => d.Source).ToDictionary(g => g.Key, g => g.Sum(d => d.Count)),
                    FailedHosts = rows.Select(d => d.PreviewHost).OfType<string>().Distinct().Order(StringComparer.Ordinal).ToList(),
                    CurrentPreviewHost = Uri.TryCreate(song.PreviewUrl, UriKind.Absolute, out var uri) ? uri.Host : null,
                    HasPreview = !string.IsNullOrEmpty(song.PreviewUrl),
                    QuizCount = quizCounts.GetValueOrDefault(r.SongId)
                };
            })
            .ToList();

        return new SongPlaybackFailuresPage { Items = items, TotalCount = totalCount, Page = page, PageSize = pageSize };
    }
}

public sealed record SongQuizDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string PublicationStatus { get; init; }
    public required bool IsPartyOnly { get; init; }
}

/// <summary>The quizzes that use a song (for the admin sheet).</summary>
public sealed record GetSongQuizzesQuery(Guid SongId) : IQuery<IReadOnlyList<SongQuizDto>>;

internal sealed class GetSongQuizzesQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetSongQuizzesQuery, IReadOnlyList<SongQuizDto>>
{
    public async Task<Result<IReadOnlyList<SongQuizDto>>> Handle(GetSongQuizzesQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<IReadOnlyList<SongQuizDto>>(UserErrors.NotAuthorized);
        }

        var quizzes = await context.Quizzes.AsNoTracking()
            .Where(q => q.Sections.Any(s => s.Questions.Any(qq => qq.SongId == query.SongId)))
            .OrderByDescending(q => q.Created)
            .Take(100)
            .Select(q => new { q.Id, q.Title, q.PublicationStatus, q.IsPartyOnly })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return quizzes
            .Select(q => new SongQuizDto { Id = q.Id, Title = q.Title, PublicationStatus = q.PublicationStatus.ToString(), IsPartyOnly = q.IsPartyOnly })
            .ToList();
    }
}

internal static class SongQuizzes
{
    /// <summary>How many distinct quizzes use each of the songs.</summary>
    public static async Task<Dictionary<Guid, int>> CountBySongAsync(IApplicationDbContext context, IReadOnlyCollection<Guid> songIds, CancellationToken cancellationToken)
    {
        if (songIds.Count == 0)
        {
            return [];
        }

        var pairs = await context.Quizzes.AsNoTracking()
            .SelectMany(q => q.Sections.SelectMany(s => s.Questions).Select(qq => new { QuizId = q.Id, qq.SongId }))
            .Where(x => songIds.Contains(x.SongId))
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return pairs.GroupBy(p => p.SongId).ToDictionary(g => g.Key, g => g.Count());
    }
}

public enum SongPlaybackAction
{
    /// <summary>Look up a new preview link through the normal sources and save it.</summary>
    RefreshPreview,

    /// <summary>Remove the preview link (the song then counts as having no clip).</summary>
    RemovePreview,

    /// <summary>Clear the recorded failures.</summary>
    Resolve
}

public sealed record SongPlaybackActionResult
{
    public required bool HasPreview { get; init; }
    public string? PreviewHost { get; init; }
}

/// <summary>Admin fixes from the "songs that don't play" overview.</summary>
public sealed record SongPlaybackActionCommand(Guid SongId, SongPlaybackAction Action) : ICommand<SongPlaybackActionResult>;

internal sealed partial class SongPlaybackActionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IPreviewLookupService previewLookup,
    ICacheInvalidationService cacheInvalidation,
    ILogger<SongPlaybackActionCommandHandler> logger
) : ICommandHandler<SongPlaybackActionCommand, SongPlaybackActionResult>
{
    public async Task<Result<SongPlaybackActionResult>> Handle(SongPlaybackActionCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<SongPlaybackActionResult>(UserErrors.NotAuthorized);
        }

        var song = await context.Songs.FirstOrDefaultAsync(s => s.Id == command.SongId, cancellationToken).ConfigureAwait(false);
        if (song is null)
        {
            return Result.Failure<SongPlaybackActionResult>(SongErrors.NotFound);
        }

        switch (command.Action)
        {
            case SongPlaybackAction.RefreshPreview:
                var lookup = await previewLookup
                    .LookupPreviewUrlAsync(song.Isrc, song.Artist, song.Title, cancellationToken)
                    .ConfigureAwait(false);
                if (lookup.IsFailure)
                {
                    return Result.Failure<SongPlaybackActionResult>(PlaybackFailureErrors.LookupFailed);
                }

                song.PreviewUrl = lookup.Value;
                break;
            case SongPlaybackAction.RemovePreview:
                song.PreviewUrl = null;
                break;
            case SongPlaybackAction.Resolve:
                var failures = await context.SongPlaybackFailures
                    .Where(f => f.SongId == song.Id)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                context.SongPlaybackFailures.RemoveRange(failures);
                break;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (command.Action != SongPlaybackAction.Resolve)
        {
            // Cached quizzes carry the old link
            cacheInvalidation.InvalidateAllQuizzes();
        }

        LogAction(command.Action, song.Id, currentUser.UserId);

        return new SongPlaybackActionResult
        {
            HasPreview = !string.IsNullOrEmpty(song.PreviewUrl),
            PreviewHost = Uri.TryCreate(song.PreviewUrl, UriKind.Absolute, out var uri) ? uri.Host : null
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Playback fix {Action} on song {SongId} by {AdminUserId}")]
    private partial void LogAction(SongPlaybackAction action, Guid songId, Guid? adminUserId);
}
