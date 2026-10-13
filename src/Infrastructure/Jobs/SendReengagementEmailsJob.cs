using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Reengagement.Commands;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Sends queued re-engagement emails in paced batches. Polls every few minutes; a batch only
/// starts once <c>BatchIntervalMinutes</c> have passed since the previous attempt. All state
/// lives in the ReengagementRecipients table, so the campaign survives restarts.
/// </summary>
[DisallowConcurrentExecution]
internal sealed partial class SendReengagementEmailsJob(
    IApplicationDbContext dbContext,
    IServiceScopeFactory scopeFactory,
    IReengagementSettings settings,
    ILogger<SendReengagementEmailsJob> logger
) : IJob
{
    internal const string Name = nameof(SendReengagementEmailsJob);
    internal const string TriggerName = $"{Name}Trigger";

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;

        var batch = await dbContext.ReengagementRecipients
            .AsNoTracking()
            .Where(r => r.Status == ReengagementStatus.Queued)
            .OrderBy(r => r.QueuedOnUtc)
            .ThenBy(r => r.Id)
            .Select(r => r.Id)
            .Take(settings.BatchSize)
            .ToListAsync(ct)
            .ConfigureAwait(false);

        if (batch.Count == 0)
        {
            return;
        }

        var lastAttempt = await dbContext.ReengagementRecipients
            .MaxAsync(r => r.LastAttemptOnUtc, ct)
            .ConfigureAwait(false);

        if (lastAttempt is not null && DateTimeOffset.UtcNow - lastAttempt < TimeSpan.FromMinutes(settings.BatchIntervalMinutes))
        {
            return;
        }

        LogBatchStarting(batch.Count);

        foreach (var recipientId in batch)
        {
            if (ct.IsCancellationRequested)
            {
                break;
            }

            // One scope per recipient: a failed SaveChanges can't poison the next recipient
            var scope = scopeFactory.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                var handler = scope.ServiceProvider
                    .GetRequiredService<ICommandHandler<ProcessReengagementRecipientCommand, ReengagementStatus>>();
                try
                {
                    var result = await handler
                        .Handle(new ProcessReengagementRecipientCommand { RecipientId = recipientId }, ct)
                        .ConfigureAwait(false);

                    if (result.IsFailure)
                    {
                        LogRecipientFailed(recipientId, result.ApplicationError.Message);
                    }
                }
#pragma warning disable CA1031 // One bad recipient must not stop the batch
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    LogRecipientFailed(recipientId, ex.Message);
                }
            }
        }

        LogBatchFinished(batch.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting re-engagement batch of {Count} recipients")]
    private partial void LogBatchStarting(int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Finished re-engagement batch of {Count} recipients")]
    private partial void LogBatchFinished(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Re-engagement processing failed for recipient {RecipientId}: {Error}")]
    private partial void LogRecipientFailed(Guid recipientId, string error);
}
