using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Moderation reviews are queued in Quartz's in-memory store, so an API restart can drop them.
/// This job finds pending quizzes that were never reviewed after entering the queue and queues them again.
/// </summary>
[DisallowConcurrentExecution]
internal sealed partial class SweepUnmoderatedQuizzesJob(
    IApplicationDbContext dbContext,
    IModerationSettings settings,
    IModerationJobTrigger jobTrigger,
    ILogger<SweepUnmoderatedQuizzesJob> logger
) : IJob
{
    internal const string Name = nameof(SweepUnmoderatedQuizzesJob);
    internal const string TriggerName = $"{Name}Trigger";

    private const int BatchSize = 20;
    private static readonly TimeSpan GracePeriod = TimeSpan.FromMinutes(5);

    public async Task Execute(IJobExecutionContext context)
    {
        if (settings.Mode == ModerationMode.Off)
        {
            return;
        }

        var cutoff = DateTimeOffset.UtcNow - GracePeriod;
        var quizIds = await dbContext.Quizzes
            .AsNoTracking()
            .Where(q => q.PublicationStatus == PublicationStatus.PendingApproval
                        && q.LastModified < cutoff
                        && !dbContext.QuizModerationReviews.Any(r => r.QuizId == q.Id && r.Created >= q.LastModified))
            .OrderBy(q => q.LastModified)
            .Select(q => q.Id)
            .Take(BatchSize)
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false);

        foreach (var quizId in quizIds)
        {
            await jobTrigger.TriggerQuizReviewAsync(quizId).ConfigureAwait(false);
        }

        if (quizIds.Count > 0)
        {
            LogQueued(logger, quizIds.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Queued moderation reviews for {Count} pending quizzes that had none")]
    private static partial void LogQueued(ILogger logger, int count);
}
