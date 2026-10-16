using Application.Abstractions.Messaging;
using Application.Features.Retention.Commands;

using Infrastructure.Options;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Quartz;

namespace Infrastructure.Jobs;

/// <summary>
/// Daily job that enforces the data-retention periods from the privacy policy.
/// </summary>
[DisallowConcurrentExecution]
internal sealed partial class DataRetentionJob(
    ICommandHandler<ApplyDataRetentionCommand, DataRetentionResult> handler,
    IOptions<RetentionOptions> options,
    ILogger<DataRetentionJob> logger
) : IJob
{
    internal const string Name = nameof(DataRetentionJob);
    internal const string TriggerName = $"{Name}Trigger";

    public async Task Execute(IJobExecutionContext context)
    {
        var retention = options.Value;

        var command = new ApplyDataRetentionCommand
        {
            Now = DateTimeOffset.UtcNow,
            UnverifiedAccountRetention = TimeSpan.FromDays(retention.UnverifiedAccountDays),
            ReengagementProtection = TimeSpan.FromDays(retention.ReengagementProtectionDays),
            ContactMessageRetention = TimeSpan.FromDays(retention.ContactMessageDays),
            TokenRetention = TimeSpan.FromDays(retention.TokenDays),
            IpAddressRetention = TimeSpan.FromDays(retention.IpAddressDays),
            ReportRetention = TimeSpan.FromDays(retention.ReportDays),
            PartyRetention = TimeSpan.FromDays(retention.PartyDays)
        };

        var result = await handler.Handle(command, context.CancellationToken).ConfigureAwait(false);

        if (result.IsFailure)
        {
            LogRetentionFailed(logger, result.ApplicationError.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Data retention job failed: {Error}")]
    private static partial void LogRetentionFailed(ILogger logger, string error);
}
