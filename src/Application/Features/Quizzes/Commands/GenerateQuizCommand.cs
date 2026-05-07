using System.Security.Cryptography;
using System.Text.RegularExpressions;

using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

public sealed record GenerateQuizCommand : ICommand<JobInstance>
{
    public IReadOnlyList<Guid>? SongIds { get; init; }
    public IReadOnlyList<string>? SpotifyTrackIds { get; init; }
    public string? PlaylistUrl { get; init; }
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
    private const int MaxPlaylistSongs = 25;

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

        // Resolve track IDs from PlaylistUrl if provided
        IReadOnlyList<string>? spotifyTrackIds = command.SpotifyTrackIds;
        if (!string.IsNullOrWhiteSpace(command.PlaylistUrl))
        {
            var playlistResult = await ResolvePlaylistTrackIdsAsync(command.PlaylistUrl, cancellationToken)
                .ConfigureAwait(false);
            if (playlistResult.IsFailure)
            {
                return Result.Failure<JobInstance>(playlistResult.ApplicationError);
            }
            spotifyTrackIds = playlistResult.Value;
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

        var quizId = Guid.NewGuid();

        var useCreditResult = await creditService
            .UseCreditAsync(userId, quizId, cancellationToken)
            .ConfigureAwait(false);

        if (useCreditResult.IsFailure && !isAdmin)
        {
            return Result.Failure<JobInstance>(useCreditResult.ApplicationError);
        }

        await jobStatusService
            .SetStatusAsync(quizId, userId, cancellationToken)
            .ConfigureAwait(false);

        var needsVerification = songs.Any(s => !s.IsOriginalReleaseVerified);

        string jobKey;
        if (needsVerification)
        {
            var songIds = songs.Select(s => s.Id).ToArray();
            jobKey = await jobTrigger
                .TriggerUpdateSongsAndGenerateQuizJob(quizId, songIds, userId)
                .ConfigureAwait(false);
        }
        else
        {
            jobKey = await jobTrigger
                .TriggerGenerateQuizJob(quizId, songs, userId)
                .ConfigureAwait(false);
        }

        return new JobInstance
        {
            Identifier = jobKey
        };
    }

    private async Task<Result<IReadOnlyList<string>>> ResolvePlaylistTrackIdsAsync(
        string playlistUrl,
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

        var allIds = tracksResult.Value
            .Where(t => !string.IsNullOrEmpty(t.Identifier))
            .Select(t => t.Identifier)
            .Distinct()
            .ToArray();

        if (allIds.Length < 2)
        {
            return Result.Failure<IReadOnlyList<string>>(QuizErrors.InsufficientSongs);
        }

        // Random sample up to MaxPlaylistSongs to match validator cap and keep quiz length sensible.
        IReadOnlyList<string> sampled = allIds.Length <= MaxPlaylistSongs
            ? allIds
            : SampleWithoutReplacement(allIds, MaxPlaylistSongs);

        return Result.Success(sampled);
    }

    private static string[] SampleWithoutReplacement(string[] source, int count)
    {
        // Partial Fisher-Yates over a copy: O(count) work, unbiased sampling without replacement.
        var copy = (string[])source.Clone();
        for (var i = 0; i < count; i++)
        {
            var j = i + RandomNumberGenerator.GetInt32(copy.Length - i);
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }
        return copy[..count];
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
