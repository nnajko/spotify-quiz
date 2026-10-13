using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Microsoft.Extensions.Logging;

namespace Infrastructure.Jobs;

/// <summary>
/// Shared failure path for the quiz generation jobs and the stuck-job sweeper.
/// </summary>
internal static partial class QuizGenerationFailure
{
    /// <summary>
    /// Marks the generation as failed and refunds the credit. The refund only happens when this
    /// call is the one that moved the status out of an active phase, so concurrent failure paths
    /// (job catch-all vs. sweeper) refund at most once, and a completed quiz is never refunded.
    /// </summary>
    public static async Task FailAndRefundAsync(
        IJobStatusService jobStatusService,
        ICreditService creditService,
        ILogger logger,
        Guid quizId,
        Guid? ownerId,
        string errorMessage,
        CancellationToken ct = default)
    {
        var transitioned = await jobStatusService
            .MarkFailedAsync(quizId, errorMessage, ct)
            .ConfigureAwait(false);

        if (!transitioned)
        {
            LogAlreadyFinished(logger, quizId);
            return;
        }

        if (ownerId is not { } userId || userId == Guid.Empty)
        {
            return;
        }

        var refundResult = await creditService
            .RefundCreditAsync(userId, quizId, ct)
            .ConfigureAwait(false);

        if (refundResult.IsSuccess)
        {
            LogCreditRefunded(logger, userId, quizId);
        }
        else
        {
            LogCreditRefundFailed(logger, userId, quizId, refundResult.ApplicationError.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Quiz generation {quizId} already failed or completed; not refunding again")]
    private static partial void LogAlreadyFinished(ILogger logger, Guid quizId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refunded credit to user {userId} for failed quiz {quizId}")]
    private static partial void LogCreditRefunded(ILogger logger, Guid userId, Guid quizId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to refund credit to user {userId} for quiz {quizId}: {errorMessage}")]
    private static partial void LogCreditRefundFailed(ILogger logger, Guid userId, Guid quizId, string errorMessage);
}
