using Application.Abstractions.Messaging;
using Application.Features.Mailings;

using Domain.Enums;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Sends admin mailings ("Utskick") in paced batches: runs every minute and sends at most
/// <c>Mailings:PerMinute</c> emails, within the rolling <c>Mailings:DailyLimit</c>. All state lives
/// in the MailingRecipients table, so sending continues after a restart.
/// </summary>
[DisallowConcurrentExecution]
internal sealed partial class SendMailingsJob(
    IServiceScopeFactory scopeFactory,
    ILogger<SendMailingsJob> logger
) : IJob
{
    internal const string Name = nameof(SendMailingsJob);
    internal const string TriggerName = $"{Name}Trigger";

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;

        IReadOnlyList<Guid> batch;
        var selectScope = scopeFactory.CreateAsyncScope();
        await using (selectScope.ConfigureAwait(false))
        {
            var select = selectScope.ServiceProvider
                .GetRequiredService<ICommandHandler<SelectMailingBatchCommand, IReadOnlyList<Guid>>>();
            var result = await select.Handle(new SelectMailingBatchCommand(), ct).ConfigureAwait(false);
            if (result.IsFailure || result.Value.Count == 0)
            {
                return;
            }

            batch = result.Value;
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
                    .GetRequiredService<ICommandHandler<ProcessMailingRecipientCommand, MailingRecipientStatus>>();
                try
                {
                    var result = await handler.Handle(new ProcessMailingRecipientCommand(recipientId), ct).ConfigureAwait(false);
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
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sending mailing batch of {Count} recipients")]
    private partial void LogBatchStarting(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Mailing processing failed for recipient {RecipientId}: {Error}")]
    private partial void LogRecipientFailed(Guid recipientId, string error);
}
