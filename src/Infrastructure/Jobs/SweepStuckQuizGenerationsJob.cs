using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Periodically scans <c>QuizGenerationStatuses</c> for rows still in an active phase
/// (Queued / ProcessingSongs / GeneratingQuiz) past the stuck threshold and marks them
/// Failed + refunds the credit. Catches generation jobs that died without running their
/// own catch-all (e.g. process crash, OOM, host shutdown).
/// </summary>
[DisallowConcurrentExecution]
internal sealed partial class SweepStuckQuizGenerationsJob(
    IApplicationDbContext dbContext,
    IJobStatusService jobStatusService,
    ICreditService creditService,
    ILogger<SweepStuckQuizGenerationsJob> logger
) : IJob
{
    internal const string Name = nameof(SweepStuckQuizGenerationsJob);
    internal const string TriggerName = $"{Name}Trigger";

    // Anything in an active phase older than this is treated as crashed. Set generously to
    // avoid false positives that race a still-running job — see the abort guard in
    // GenerateQuizJob.Execute, which is the second line of defence.
    private static readonly TimeSpan StuckThreshold = TimeSpan.FromMinutes(30);

    private static readonly GenerationPhase[] ActivePhases =
    [
        GenerationPhase.Queued,
        GenerationPhase.ProcessingSongs,
        GenerationPhase.GeneratingQuiz
    ];

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var cutoff = DateTimeOffset.UtcNow - StuckThreshold;

        var stuck = await dbContext.QuizGenerationStatuses
            .Where(s => ActivePhases.Contains(s.Phase) && s.StartedAt < cutoff)
            .Select(s => new { s.QuizId, s.OwnerId, s.StartedAt, s.Phase })
            .ToListAsync(ct)
            .ConfigureAwait(false);

        if (stuck.Count == 0)
        {
            return;
        }

        LogSweeping(logger, stuck.Count);

        foreach (var row in stuck)
        {
            LogMarkingFailed(logger, row.QuizId, row.Phase.ToString(), row.StartedAt);

            await jobStatusService
                .MarkFailedAsync(
                    row.QuizId,
                    "Quiz generation timed out — the job did not complete within the expected time.",
                    ct)
                .ConfigureAwait(false);

            if (row.OwnerId == Guid.Empty)
            {
                continue;
            }

            var refund = await creditService.RefundCreditAsync(row.OwnerId, row.QuizId).ConfigureAwait(false);
            if (refund.IsSuccess)
            {
                LogCreditRefunded(logger, row.OwnerId, row.QuizId);
            }
            else
            {
                LogCreditRefundFailed(logger, row.OwnerId, row.QuizId, refund.ApplicationError.Message);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Stuck-job sweeper found {count} stuck quiz generation(s)")]
    private static partial void LogSweeping(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Marking stuck quiz {quizId} as failed (phase={phase}, started={startedAt})")]
    private static partial void LogMarkingFailed(ILogger logger, Guid quizId, string phase, DateTimeOffset startedAt);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refunded credit to user {userId} for stuck quiz {quizId}")]
    private static partial void LogCreditRefunded(ILogger logger, Guid userId, Guid quizId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to refund credit to user {userId} for stuck quiz {quizId}: {errorMessage}")]
    private static partial void LogCreditRefundFailed(ILogger logger, Guid userId, Guid quizId, string errorMessage);
}
