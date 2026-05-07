using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

internal sealed partial class BackfillSongPreviewsJob(
    IApplicationDbContext dbContext,
    IPreviewLookupService previewLookupService,
    IBackfillStatusService statusService,
    ILogger<BackfillSongPreviewsJob> logger
) : IJob
{
    internal const string Name = nameof(BackfillSongPreviewsJob);
    private const int ChunkSize = 25;

    public async Task Execute(IJobExecutionContext context)
    {
        var cancellationToken = context.CancellationToken;

        try
        {
            // Snapshot the IDs of songs missing previews up front. Iterating this fixed list keeps
            // the loop strictly advancing — earlier versions re-queried `PreviewUrl == null` each
            // chunk, which looped forever when none of the songs in a chunk got a match
            // (the same rows kept matching the WHERE on every iteration).
            var missingIds = await dbContext.Songs
                .Where(s => s.PreviewUrl == null)
                .Select(s => s.Id)
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);

            if (!statusService.TryStart(missingIds.Length))
            {
                LogAlreadyRunning(logger);
                return;
            }

            LogStarting(logger, missingIds.Length);

            foreach (var batch in missingIds.Chunk(ChunkSize))
            {
                if (cancellationToken.IsCancellationRequested) break;

                var chunk = await dbContext.Songs
                    .Where(s => batch.Contains(s.Id))
                    .ToArrayAsync(cancellationToken)
                    .ConfigureAwait(false);

                var updatedInChunk = 0;
                var noMatchInChunk = 0;

                foreach (var song in chunk)
                {
                    if (cancellationToken.IsCancellationRequested) break;

                    // A song that was concurrently filled by another flow (e.g. a quiz generation)
                    // since we snapshotted IDs — skip it.
                    if (!string.IsNullOrEmpty(song.PreviewUrl))
                    {
                        continue;
                    }

                    var lookup = await previewLookupService
                        .LookupPreviewUrlAsync(song.Isrc, song.Artist, song.Title, cancellationToken)
                        .ConfigureAwait(false);

                    if (lookup.IsSuccess && !string.IsNullOrEmpty(lookup.Value))
                    {
                        song.PreviewUrl = lookup.Value;
                        updatedInChunk++;
                    }
                    else
                    {
                        noMatchInChunk++;
                    }
                }

                if (updatedInChunk > 0)
                {
                    await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                }

                statusService.ReportProgress(chunk.Length, updatedInChunk, noMatchInChunk);
            }

            statusService.Complete();
            LogCompleted(logger);
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            statusService.Fail("Job was cancelled");
            LogCancelled(logger);
            throw;
        }
#pragma warning disable CA1031 // intentional: surface the failure via status, don't crash the scheduler
        catch (Exception ex)
        {
            statusService.Fail(ex.Message);
            LogFailed(logger, ex);
        }
#pragma warning restore CA1031
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Backfill already running, skipping new trigger")]
    private static partial void LogAlreadyRunning(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting preview backfill for {totalMissing} songs")]
    private static partial void LogStarting(ILogger logger, int totalMissing);

    [LoggerMessage(Level = LogLevel.Information, Message = "Preview backfill completed")]
    private static partial void LogCompleted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Preview backfill cancelled")]
    private static partial void LogCancelled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Preview backfill failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
