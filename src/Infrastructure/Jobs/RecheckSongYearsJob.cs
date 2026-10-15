using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Features.Songs.YearVerification;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Re-checks the original release year of songs that haven't been checked with the current rules
/// (<see cref="SongYearVerification"/>), in batches of one AI call each. Admin-triggered from
/// System → Verktyg; songs that stay unreliable simply get no "Gissa året" step.
/// </summary>
internal sealed partial class RecheckSongYearsJob(
    IApplicationDbContext dbContext,
    IAiService aiService,
    ISongYearRecheckStatusService statusService,
    ILogger<RecheckSongYearsJob> logger
) : IJob
{
    internal const string Name = nameof(RecheckSongYearsJob);
    private const int ChunkSize = 25;

    public async Task Execute(IJobExecutionContext context)
    {
        var cancellationToken = context.CancellationToken;

        try
        {
            // Snapshot the ids so the loop always advances, even when a batch fails.
            var pendingIds = await dbContext.Songs
                .Where(s => s.YearCheckedOnUtc == null)
                .OrderBy(s => s.Id)
                .Select(s => s.Id)
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);

            if (!statusService.TryStart(pendingIds.Length))
            {
                LogAlreadyRunning(logger);
                return;
            }

            LogStarting(logger, pendingIds.Length);

            foreach (var batch in pendingIds.Chunk(ChunkSize))
            {
                if (cancellationToken.IsCancellationRequested) break;

                var songs = await dbContext.Songs
                    .Where(s => batch.Contains(s.Id) && s.YearCheckedOnUtc == null)
                    .ToArrayAsync(cancellationToken)
                    .ConfigureAwait(false);

                if (songs.Length == 0)
                {
                    statusService.ReportProgress(batch.Length, 0, 0);
                    continue;
                }

                var result = await aiService.GetBatchSongInformationAsync(songs).ConfigureAwait(false);
                if (result.IsFailure)
                {
                    // Leave the batch unchecked so a later run retries it.
                    LogBatchFailed(logger, result.ApplicationError.Message);
                    statusService.ReportProgress(batch.Length, 0, songs.Length);
                    continue;
                }

                var lookup = SongYearVerification.ToLookup(result.Value);
                var now = DateTime.UtcNow;
                var reliable = 0;

                foreach (var song in songs)
                {
                    lookup.TryGetValue(song.Id, out var info);
                    SongYearVerification.Apply(song, info, now);
                    if (song.IsYearReliable) reliable++;
                }

                await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                statusService.ReportProgress(batch.Length, reliable, songs.Length - reliable);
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Year re-check already running, skipping new trigger")]
    private static partial void LogAlreadyRunning(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting year re-check for {total} songs")]
    private static partial void LogStarting(ILogger logger, int total);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Year re-check batch failed: {error}")]
    private static partial void LogBatchFailed(ILogger logger, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Year re-check completed")]
    private static partial void LogCompleted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Year re-check cancelled")]
    private static partial void LogCancelled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Year re-check failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
