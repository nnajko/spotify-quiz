using System.Text.RegularExpressions;

using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Common;
using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

public sealed record GenerateQuizCommand : ICommand<JobInstance>
{
    public IReadOnlyList<Guid>? SongIds { get; init; }
    public IReadOnlyList<string>? SpotifyTrackIds { get; init; }
    public string? PlaylistUrl { get; init; }

    /// <summary>
    /// Up to <see cref="MaxPlaylists"/> public playlist URLs. With more than one, each playlist
    /// becomes its own round, titled after the playlist. Takes precedence over <see cref="PlaylistUrl"/>.
    /// </summary>
    public IReadOnlyList<string>? PlaylistUrls { get; init; }

    /// <summary>Question style for the AI. Defaults to <see cref="QuizStyle.Classic"/>.</summary>
    public QuizStyle Style { get; init; } = QuizStyle.Classic;

    /// <summary>
    /// Target size when sampling from playlists. Null means Medium for paying users and Short for
    /// free users. Always capped by the user's tier.
    /// </summary>
    public QuizLength? Length { get; init; }

    /// <summary>Optional season slug (e.g. "julquiz") that themes the questions and titles.</summary>
    public string? Theme { get; init; }

    /// <summary>Admin only: extra instructions added to the prompt.</summary>
    public string? PromptGuidance { get; init; }

    /// <summary>Admin only: season slug whose curated list the finished quiz is appended to.</summary>
    public string? AddToSeason { get; init; }

    /// <summary>Admin only: publish the quiz as soon as it's generated.</summary>
    public bool PublishImmediately { get; init; }

    /// <summary>
    /// Admin only: the quiz gets no owner and shows as made by Quizlas (like other system
    /// quizzes). Set by the backoffice generate endpoint.
    /// </summary>
    public bool SystemOwned { get; init; }

    /// <summary>Whether any of the admin-only options are set.</summary>
    public bool UsesAdminOptions =>
        !string.IsNullOrWhiteSpace(PromptGuidance) || !string.IsNullOrWhiteSpace(AddToSeason) || PublishImmediately || SystemOwned;

    public const int MaxPlaylists = 3;

    /// <summary>Number of songs a playlist-based quiz aims for, given the length and the tier cap.</summary>
    public static int TargetSongCount(QuizLength? length, int tierCap)
    {
        var effective = length ?? (tierCap > QuizSongLimits.FreeTierMax ? QuizLength.Medium : QuizLength.Short);
        var wanted = effective switch
        {
            QuizLength.Short => QuizSongLimits.ShortLength,
            QuizLength.Long => QuizSongLimits.LongLength,
            _ => QuizSongLimits.MediumLength
        };
        return Math.Min(wanted, tierCap);
    }
}

internal sealed class GenerateQuizCommandHandler(
    IApplicationDbContext context,
    IJobTrigger jobTrigger,
    ICurrentUser currentUser,
    ICreditService creditService,
    ISpotifyApiService spotifyApiService,
    IPreviewLookupService previewLookupService,
    IJobStatusService jobStatusService
) : ICommandHandler<GenerateQuizCommand, JobInstance>
{
    private const int RateLimitMinutes = 30;

    private static readonly Regex PlaylistUrlRegex = new(
        @"(?:https?://(?:open|play)\.spotify\.com/(?:intl-[a-z]+/)?playlist/|spotify:playlist:)?([a-zA-Z0-9]{22})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public async Task<Result<JobInstance>> Handle(GenerateQuizCommand command, CancellationToken cancellationToken = default)
    {
        // Verify user is authenticated
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<JobInstance>(UserErrors.Unauthorized);
        }

        // Admins bypass rate limiting and credit checks
        var isAdmin = currentUser.IsAdmin;

        if (command.UsesAdminOptions && !isAdmin)
        {
            return Result.Failure<JobInstance>(UserErrors.NotAuthorized);
        }

        if (!isAdmin)
        {
            var canGenerateResult = await creditService
                .CanGenerateQuizAsync(userId, RateLimitMinutes, cancellationToken)
                .ConfigureAwait(false);

            if (canGenerateResult.IsFailure)
            {
                return Result.Failure<JobInstance>(canGenerateResult.ApplicationError);
            }
        }

        // Free-tier users (never paid) get smaller quizzes; paying users and admins get the full cap.
        var maxSongs = isAdmin
            ? QuizSongLimits.PaidTierMax
            : await creditService.GetMaxSongsPerQuizAsync(userId, cancellationToken).ConfigureAwait(false);

        var playlistUrls = GetPlaylistUrls(command);

        // Playlists are sampled down to the chosen length (never above the tier cap).
        var targetSongs = GenerateQuizCommand.TargetSongCount(command.Length, maxSongs);

        // Reject oversized explicit selections before doing any Spotify/preview lookups or
        // inserting songs. (Playlists are sampled down to targetSongs below instead.)
        if (playlistUrls.Count == 0 &&
            ((command.SpotifyTrackIds?.Distinct().Count() ?? 0) > maxSongs ||
             (command.SongIds?.Distinct().Count() ?? 0) > maxSongs))
        {
            return Result.Failure<JobInstance>(QuizErrors.TooManySongsForFreeTier);
        }

        // Resolve track IDs from the playlist URL(s) if provided
        IReadOnlyList<string>? spotifyTrackIds = command.SpotifyTrackIds;
        IReadOnlyList<PlannedRound>? plannedRounds = null;
        var sourcePlaylistIds = GetSourcePlaylistIds(playlistUrls);
        if (playlistUrls.Count == 1)
        {
            var playlistResult = await ResolvePlaylistTrackIdsAsync(playlistUrls[0], targetSongs, cancellationToken)
                .ConfigureAwait(false);
            if (playlistResult.IsFailure)
            {
                return Result.Failure<JobInstance>(playlistResult.ApplicationError);
            }
            spotifyTrackIds = playlistResult.Value;
        }
        else if (playlistUrls.Count > 1)
        {
            var roundsResult = await PlanPlaylistRoundsAsync(playlistUrls, targetSongs, cancellationToken)
                .ConfigureAwait(false);
            if (roundsResult.IsFailure)
            {
                return Result.Failure<JobInstance>(roundsResult.ApplicationError);
            }
            plannedRounds = roundsResult.Value;
            spotifyTrackIds = [.. plannedRounds.SelectMany(r => r.TrackIds)];
        }

        // Resolve songs either from SongIds or SpotifyTrackIds
        Song[] songs;
        if (spotifyTrackIds is { Count: > 0 })
        {
            var upsertResult = await UpsertSongsFromSpotifyAsync(spotifyTrackIds, cancellationToken)
                .ConfigureAwait(false);

            if (upsertResult.IsFailure)
            {
                return Result.Failure<JobInstance>(upsertResult.ApplicationError);
            }

            songs = upsertResult.Value;
        }
        else if (command.SongIds is { Count: > 0 })
        {
            songs = await context.Songs
                .Where(x => command.SongIds.Contains(x.Id))
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);

            if (songs.Length != command.SongIds.Count)
            {
                return Result.Failure<JobInstance>(SongErrors.NotFound);
            }
        }
        else
        {
            return Result.Failure<JobInstance>(QuizErrors.InsufficientSongs);
        }

        if (songs.Length < 2)
        {
            return Result.Failure<JobInstance>(QuizErrors.InsufficientSongs);
        }

        // Enforce the per-user cap for explicit selections (the static validator only
        // enforces the absolute 25-song ceiling; free-tier users are limited further).
        if (songs.Length > maxSongs)
        {
            return Result.Failure<JobInstance>(QuizErrors.TooManySongsForFreeTier);
        }

        // Multi-playlist quizzes: one round per playlist, in the order the playlists were given.
        // Tracks Spotify couldn't resolve are skipped; a round left empty is dropped.
        QuizRound[]? rounds = null;
        if (plannedRounds is not null)
        {
            var songIdByIdentifier = songs.ToDictionary(s => s.Identifier, s => s.Id, StringComparer.Ordinal);
            rounds = [.. plannedRounds
                .Select(r => new QuizRound(
                    r.Title,
                    [.. r.TrackIds.Where(songIdByIdentifier.ContainsKey).Select(id => songIdByIdentifier[id])]))
                .Where(r => r.SongIds.Count > 0)];
        }

        var quizId = Guid.NewGuid();

        // Admins don't spend credits. For everyone else the rate limit is re-checked atomically
        // with consuming the credit, so concurrent requests can't both get through.
        if (!isAdmin)
        {
            var useCreditResult = await creditService
                .UseCreditAsync(userId, quizId, RateLimitMinutes, cancellationToken)
                .ConfigureAwait(false);

            if (useCreditResult.IsFailure)
            {
                return Result.Failure<JobInstance>(useCreditResult.ApplicationError);
            }
        }

        string jobKey;
        try
        {
            await jobStatusService
                .SetStatusAsync(quizId, userId, cancellationToken)
                .ConfigureAwait(false);

            var needsVerification = songs.Any(s => !s.IsOriginalReleaseVerified);
            var extras = BuildExtras(command, userId);
            // System quizzes have no owner; the generation status still belongs to the admin so
            // their progress shows up in the UI.
            Guid? quizOwnerId = command.SystemOwned ? null : userId;

            if (needsVerification)
            {
                var songIds = songs.Select(s => s.Id).ToArray();
                jobKey = await jobTrigger
                    .TriggerUpdateSongsAndGenerateQuizJob(quizId, songIds, quizOwnerId, rounds, command.Style, sourcePlaylistIds, extras)
                    .ConfigureAwait(false);
            }
            else
            {
                jobKey = await jobTrigger
                    .TriggerGenerateQuizJob(quizId, songs, quizOwnerId, rounds, command.Style, sourcePlaylistIds, extras)
                    .ConfigureAwait(false);
            }
        }
        catch
        {
            // The credit is already spent but no job will run (and without a status row the
            // stuck-job sweeper can't refund it), so give it back before failing the request.
            if (!isAdmin)
            {
                await creditService.RefundCreditAsync(userId, quizId, CancellationToken.None).ConfigureAwait(false);
            }

            throw;
        }

        return new JobInstance
        {
            Identifier = jobKey,
            QuizId = quizId
        };
    }

    private static QuizGenerationExtras? BuildExtras(GenerateQuizCommand command, Guid userId)
    {
        var theme = SeasonCatalog.Find(command.Theme)?.Slug;
        var guidance = string.IsNullOrWhiteSpace(command.PromptGuidance) ? null : command.PromptGuidance.Trim();
        var season = SeasonCatalog.Find(command.AddToSeason)?.Slug;

        if (theme is null && guidance is null && season is null && !command.PublishImmediately)
        {
            return null;
        }

        return new QuizGenerationExtras
        {
            Theme = theme,
            PromptGuidance = guidance,
            AddToSeason = season,
            PublishImmediately = command.PublishImmediately,
            ReviewerId = command.PublishImmediately ? userId : null
        };
    }

    /// <summary>Comma-separated, de-duplicated playlist ids for the quiz, or null when not generated from playlists.</summary>
    private static string? GetSourcePlaylistIds(IReadOnlyList<string> playlistUrls)
    {
        var ids = playlistUrls
            .Select(url => PlaylistUrlRegex.Match(url))
            .Where(m => m.Success)
            .Select(m => m.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return ids.Length == 0 ? null : string.Join(',', ids);
    }

    private PreviewAwareTrackPicker CreateTrackPicker() => new(context, previewLookupService);

    private static List<string> GetPlaylistUrls(GenerateQuizCommand command)
    {
        if (command.PlaylistUrls is { Count: > 0 })
        {
            return [.. command.PlaylistUrls.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim())];
        }

        return string.IsNullOrWhiteSpace(command.PlaylistUrl) ? [] : [command.PlaylistUrl.Trim()];
    }

    private async Task<Result<IReadOnlyList<PlannedRound>>> PlanPlaylistRoundsAsync(
        IReadOnlyList<string> playlistUrls,
        int maxSongs,
        CancellationToken cancellationToken)
    {
        // Validate every URL up front, and treat the same playlist pasted twice as one.
        var playlistIds = new List<string>();
        foreach (var url in playlistUrls)
        {
            var match = PlaylistUrlRegex.Match(url);
            if (!match.Success)
            {
                return Result.Failure<IReadOnlyList<PlannedRound>>(SpotifyErrors.InvalidPlaylistUrl);
            }
            if (!playlistIds.Contains(match.Groups[1].Value, StringComparer.Ordinal))
            {
                playlistIds.Add(match.Groups[1].Value);
            }
        }

        var playlists = new List<PlaylistTracks>(playlistIds.Count);
        var tracksById = new Dictionary<string, Track>(StringComparer.Ordinal);
        for (var i = 0; i < playlistIds.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var tracksResult = await spotifyApiService.GetPlaylistTracksAsync(playlistIds[i]).ConfigureAwait(false);
            if (tracksResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<PlannedRound>>(tracksResult.ApplicationError);
            }

            // The name is only cosmetic, so fall back to a numbered round if it can't be fetched.
            var nameResult = await spotifyApiService.GetPlaylistNameAsync(playlistIds[i]).ConfigureAwait(false);
            var title = nameResult.IsSuccess ? Truncate(nameResult.Value, MaxRoundTitleLength) : $"Omgång {i + 1}";

            foreach (var track in tracksResult.Value.Where(t => !string.IsNullOrEmpty(t.Identifier)))
            {
                tracksById.TryAdd(track.Identifier, track);
            }

            playlists.Add(new PlaylistTracks(
                title,
                [.. tracksResult.Value.Where(t => !string.IsNullOrEmpty(t.Identifier)).Select(t => t.Identifier).Distinct()]));
        }

        var quotas = PlaylistRoundPlanner.PlanQuotas(playlists, maxSongs);
        if (quotas is null || quotas.Sum(q => Math.Min(q.Quota, q.TrackIds.Count)) < QuizSongLimits.Min)
        {
            return Result.Failure<IReadOnlyList<PlannedRound>>(QuizErrors.InsufficientSongs);
        }

        // Keep the fair split per playlist, but within each playlist prefer songs with previews.
        var picker = CreateTrackPicker();
        var rounds = new List<PlannedRound>(quotas.Count);
        foreach (var quota in quotas)
        {
            var picked = await picker
                .PickAsync([.. quota.TrackIds.Select(id => tracksById[id])], quota.Quota, cancellationToken)
                .ConfigureAwait(false);
            rounds.Add(new PlannedRound(quota.Title, [.. picked.Select(t => t.Identifier)]));
        }

        return Result.Success<IReadOnlyList<PlannedRound>>(rounds);
    }

    private const int MaxRoundTitleLength = 200;

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

    private async Task<Result<IReadOnlyList<string>>> ResolvePlaylistTrackIdsAsync(
        string playlistUrl,
        int maxSongs,
        CancellationToken cancellationToken)
    {
        var match = PlaylistUrlRegex.Match(playlistUrl.Trim());
        if (!match.Success)
        {
            return Result.Failure<IReadOnlyList<string>>(SpotifyErrors.InvalidPlaylistUrl);
        }

        var playlistId = match.Groups[1].Value;
        var tracksResult = await spotifyApiService.GetPlaylistTracksAsync(playlistId).ConfigureAwait(false);
        if (tracksResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<string>>(tracksResult.ApplicationError);
        }

        var tracks = tracksResult.Value
            .Where(t => !string.IsNullOrEmpty(t.Identifier))
            .DistinctBy(t => t.Identifier, StringComparer.Ordinal)
            .ToArray();

        if (tracks.Length < 2)
        {
            return Result.Failure<IReadOnlyList<string>>(QuizErrors.InsufficientSongs);
        }

        // Pick down to the user's cap, preferring songs that have a preview clip.
        var picked = await CreateTrackPicker().PickAsync(tracks, maxSongs, cancellationToken).ConfigureAwait(false);
        return Result.Success<IReadOnlyList<string>>([.. picked.Select(t => t.Identifier)]);
    }

    private async Task<Result<Song[]>> UpsertSongsFromSpotifyAsync(
        IReadOnlyList<string> spotifyTrackIds,
        CancellationToken cancellationToken)
    {
        var existingSongs = await context.Songs
            .Where(s => spotifyTrackIds.Contains(s.Identifier))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var existingByIdentifier = existingSongs.ToDictionary(s => s.Identifier);

        var newTrackIds = spotifyTrackIds
            .Where(id => !existingByIdentifier.ContainsKey(id))
            .ToList();

        if (newTrackIds.Count > 0)
        {
            var tracksResult = await spotifyApiService
                .GetTracksAsync(newTrackIds)
                .ConfigureAwait(false);

            if (tracksResult.IsFailure)
            {
                return Result.Failure<Song[]>(tracksResult.ApplicationError);
            }

            foreach (var track in tracksResult.Value)
            {
                // Prefer Spotify's own preview_url; fall back to iTunes only when Spotify has none.
                var previewUrl = track.PreviewUrl;
                if (string.IsNullOrEmpty(previewUrl))
                {
                    var previewLookup = await previewLookupService
                        .LookupPreviewUrlAsync(track.Isrc, track.Artist, track.Title, cancellationToken)
                        .ConfigureAwait(false);
                    previewUrl = previewLookup.IsSuccess ? previewLookup.Value : null;
                }

                var song = new Song
                {
                    Title = track.Title,
                    Artist = track.Artist,
                    Identifier = track.Identifier,
                    Album = track.Album,
                    Year = track.Year,
                    IsOriginalReleaseVerified = false,
                    Isrc = track.Isrc,
                    PreviewUrl = previewUrl
                };

                context.Songs.Add(song);
                existingSongs.Add(song);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return existingSongs.ToArray();
    }
}
