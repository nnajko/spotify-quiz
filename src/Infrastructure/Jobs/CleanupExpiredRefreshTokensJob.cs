using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

[DisallowConcurrentExecution]
internal sealed partial class CleanupExpiredRefreshTokensJob(
    IApplicationDbContext dbContext,
    ILogger<CleanupExpiredRefreshTokensJob> logger
) : IJob
{
    internal const string Name = nameof(CleanupExpiredRefreshTokensJob);
    internal const string TriggerName = $"{Name}Trigger";

    public async Task Execute(IJobExecutionContext context)
    {
        LogStartingCleanup(logger);

        var cutoffTime = DateTimeOffset.UtcNow;

        // One DELETE statement instead of loading every expired token (indexed on ExpiresOnUtc).
        var removed = await dbContext.RefreshTokens
            .Where(x => x.ExpiresOnUtc < cutoffTime)
            .ExecuteDeleteAsync(context.CancellationToken)
            .ConfigureAwait(false);

        if (removed == 0)
        {
            LogNoExpiredTokensFound(logger);
            return;
        }

        LogSuccessfullyRemovedTokens(logger, removed);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting cleanup of expired refresh tokens")]
    private static partial void LogStartingCleanup(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "No expired refresh tokens found")]
    private static partial void LogNoExpiredTokensFound(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Successfully removed {count} expired refresh tokens")]
    private static partial void LogSuccessfullyRemovedTokens(ILogger logger, int count);
}