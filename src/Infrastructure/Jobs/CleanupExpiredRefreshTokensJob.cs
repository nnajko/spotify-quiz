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

        var expiredTokens = await dbContext.RefreshTokens
            .Where(x => x.ExpiresOnUtc < cutoffTime)
            .ToListAsync(context.CancellationToken)
            .ConfigureAwait(false);

        if (expiredTokens.Count == 0)
        {
            LogNoExpiredTokensFound(logger);
            return;
        }

        dbContext.RefreshTokens.RemoveRange(expiredTokens);

        await dbContext.SaveChangesAsync(context.CancellationToken).ConfigureAwait(false);

        LogSuccessfullyRemovedTokens(logger, expiredTokens.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting cleanup of expired refresh tokens")]
    private static partial void LogStartingCleanup(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "No expired refresh tokens found")]
    private static partial void LogNoExpiredTokensFound(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Successfully removed {count} expired refresh tokens")]
    private static partial void LogSuccessfullyRemovedTokens(ILogger logger, int count);
}
