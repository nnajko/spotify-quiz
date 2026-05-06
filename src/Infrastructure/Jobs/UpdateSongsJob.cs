using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

internal sealed partial class UpdateSongsJob(
    IApplicationDbContext dbContext,
    IAiService aiService,
    IJobTrigger jobTrigger,
    IJobStatusService jobStatusService,
    IPreviewLookupService previewLookupService,
    ILogger<UpdateSongsJob> logger
) : IJob
{
    internal const string Name = nameof(UpdateSongsJob);

    public async Task Execute(IJobExecutionContext context)
    {
        var jobData = context.MergedJobDataMap;

        var quizId = (Guid)jobData.Get("QuizId");
        var songIds = (Guid[])jobData.Get("SongIds");
        var ownerId = jobData.Get("OwnerId") as Guid?;

        LogStartingUpdateSongs(logger, quizId, songIds.Length);

        // Update generation status to ProcessingSongs
        await jobStatusService
            .UpdatePhaseAsync(quizId, "ProcessingSongs")
            .ConfigureAwait(false);

        // Load unverified songs
        var unverifiedSongs = await dbContext.Songs
            .Where(s => songIds.Contains(s.Id) && !s.IsOriginalReleaseVerified)
            .ToArrayAsync()
            .ConfigureAwait(false);

        if (unverifiedSongs.Length > 0)
        {
            LogUpdatingSongs(logger, unverifiedSongs.Length, quizId);

            var batchResult = await aiService
                .GetBatchSongInformationAsync(unverifiedSongs)
                .ConfigureAwait(false);

            if (batchResult.IsSuccess)
            {
                // Build a lookup by song ID
                var resultLookup = batchResult.Value
                    .ToDictionary(r => Guid.Parse(r.Id), r => r);

                foreach (var song in unverifiedSongs)
                {
                    if (resultLookup.TryGetValue(song.Id, out var info) &&
                        info.ReleaseDate >= 1900 &&
                        info.ReleaseDate <= DateTime.UtcNow.Year)
                    {
                        LogSongOriginalRelease(logger, song.Artist, song.Title, info.Album, info.ReleaseDate, info.Confidence);

                        // Use Gemini's original release data
                        song.Album = info.Album;
                        song.Year = info.ReleaseDate;
                    }
                    else
                    {
                        // Keep Spotify data (already set on the song)
                        LogFallbackToSpotifyForSong(logger, song.Id, song.Artist, song.Title);
                    }

                    song.IsOriginalReleaseVerified = true;
                }
            }
            else
            {
                // Gemini failed entirely - mark all as verified with Spotify data
                LogBatchUpdateFailed(logger, quizId, batchResult.ApplicationError.Message);

                foreach (var song in unverifiedSongs)
                {
                    song.IsOriginalReleaseVerified = true;
                }
            }

            await dbContext.SaveChangesAsync().ConfigureAwait(false);
        }
        else
        {
            LogAllSongsAlreadyVerified(logger, quizId);
        }

        // Backfill iTunes preview URLs for songs missing them (legacy data created
        // before the iTunes integration, or songs whose initial lookup failed).
        var songsMissingPreview = await dbContext.Songs
            .Where(s => songIds.Contains(s.Id) && s.PreviewUrl == null)
            .ToArrayAsync()
            .ConfigureAwait(false);

        if (songsMissingPreview.Length > 0)
        {
            foreach (var song in songsMissingPreview)
            {
                var lookup = await previewLookupService
                    .LookupPreviewUrlAsync(song.Isrc, song.Artist, song.Title)
                    .ConfigureAwait(false);

                if (lookup.IsSuccess && !string.IsNullOrEmpty(lookup.Value))
                {
                    song.PreviewUrl = lookup.Value;
                }
            }

            await dbContext.SaveChangesAsync().ConfigureAwait(false);
        }

        // Chain to quiz generation
        var allSongs = await dbContext.Songs
            .Where(s => songIds.Contains(s.Id))
            .ToArrayAsync()
            .ConfigureAwait(false);

        LogChainingToQuizGeneration(logger, quizId);

        await jobTrigger
            .TriggerGenerateQuizJob(quizId, allSongs, ownerId)
            .ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting song update for QuizId: {quizId} with {songCount} songs")]
    private static partial void LogStartingUpdateSongs(ILogger logger, Guid quizId, int songCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Updating {count} unverified songs for QuizId: {quizId}")]
    private static partial void LogUpdatingSongs(ILogger logger, int count, Guid quizId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Song original release: {artist} - {title} -> Album: \"{album}\", Year: {year}, Confidence: {confidence}")]
    private static partial void LogSongOriginalRelease(ILogger logger, string artist, string title, string album, int year, string confidence);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Falling back to Spotify data for song {songId}: {artist} - {title}")]
    private static partial void LogFallbackToSpotifyForSong(ILogger logger, Guid songId, string artist, string title);

    [LoggerMessage(Level = LogLevel.Error, Message = "Batch song update failed for QuizId: {quizId}. Error: {errorMessage}. Falling back to Spotify data.")]
    private static partial void LogBatchUpdateFailed(ILogger logger, Guid quizId, string errorMessage);

    [LoggerMessage(Level = LogLevel.Information, Message = "All songs already verified for QuizId: {quizId}")]
    private static partial void LogAllSongsAlreadyVerified(ILogger logger, Guid quizId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Chaining to quiz generation for QuizId: {quizId}")]
    private static partial void LogChainingToQuizGeneration(ILogger logger, Guid quizId);
}