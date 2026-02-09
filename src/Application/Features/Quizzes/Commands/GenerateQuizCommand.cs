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
}

internal sealed class GenerateQuizCommandHandler(
    IApplicationDbContext context,
    IJobTrigger jobTrigger,
    ICurrentUser currentUser,
    ICreditService creditService,
    ISpotifyApiService spotifyApiService,
    IJobStatusService jobStatusService
) : ICommandHandler<GenerateQuizCommand, JobInstance>
{
    private const int RateLimitMinutes = 30;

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
            // Check if user can generate (has credits and is not rate limited)
            var canGenerateResult = await creditService
                .CanGenerateQuizAsync(userId, RateLimitMinutes, cancellationToken)
                .ConfigureAwait(false);

            if (canGenerateResult.IsFailure)
            {
                return Result.Failure<JobInstance>(canGenerateResult.ApplicationError);
            }
        }

        // Resolve songs either from SongIds or SpotifyTrackIds
        Song[] songs;
        if (command.SpotifyTrackIds is { Count: > 0 })
        {
            var upsertResult = await UpsertSongsFromSpotifyAsync(command.SpotifyTrackIds, cancellationToken)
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

        // Deduct credit before triggering the job (admins still use credits to maintain tracking)
        // However, admins can bypass the rate limit check above
        var useCreditResult = await creditService
            .UseCreditAsync(userId, quizId, cancellationToken)
            .ConfigureAwait(false);

        // For non-admins, credit failure is an error
        // For admins, we proceed even if they have no credits (they bypass the requirement)
        if (useCreditResult.IsFailure && !isAdmin)
        {
            return Result.Failure<JobInstance>(useCreditResult.ApplicationError);
        }

        // Track quiz generation status
        await jobStatusService
            .SetStatusAsync(quizId, userId, cancellationToken)
            .ConfigureAwait(false);

        // Check if any songs need original release verification
        var needsVerification = songs.Any(s => !s.IsOriginalReleaseVerified);

        string jobKey;
        if (needsVerification)
        {
            // Trigger update job which will chain to quiz generation
            var songIds = songs.Select(s => s.Id).ToArray();
            jobKey = await jobTrigger
                .TriggerUpdateSongsAndGenerateQuizJob(quizId, songIds, userId)
                .ConfigureAwait(false);
        }
        else
        {
            // All songs verified, go directly to quiz generation
            jobKey = await jobTrigger
                .TriggerGenerateQuizJob(quizId, songs, userId)
                .ConfigureAwait(false);
        }

        return new JobInstance
        {
            Identifier = jobKey
        };
    }

    private async Task<Result<Song[]>> UpsertSongsFromSpotifyAsync(
        IReadOnlyList<string> spotifyTrackIds,
        CancellationToken cancellationToken)
    {
        // Find which songs already exist in the database
        var existingSongs = await context.Songs
            .Where(s => spotifyTrackIds.Contains(s.Identifier))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var existingByIdentifier = existingSongs.ToDictionary(s => s.Identifier);

        // Determine which tracks need to be fetched from Spotify
        var newTrackIds = spotifyTrackIds
            .Where(id => !existingByIdentifier.ContainsKey(id))
            .ToList();

        if (newTrackIds.Count > 0)
        {
            // Batch fetch from Spotify API
            var tracksResult = await spotifyApiService
                .GetTracksAsync(newTrackIds)
                .ConfigureAwait(false);

            if (tracksResult.IsFailure)
            {
                return Result.Failure<Song[]>(tracksResult.ApplicationError);
            }

            // Create new songs from Spotify data
            foreach (var track in tracksResult.Value)
            {
                var song = new Song
                {
                    Title = track.Title,
                    Artist = track.Artist,
                    Identifier = track.Identifier,
                    Album = track.Album,
                    Year = track.Year,
                    IsOriginalReleaseVerified = false
                };

                context.Songs.Add(song);
                existingSongs.Add(song);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return existingSongs.ToArray();
    }
}
