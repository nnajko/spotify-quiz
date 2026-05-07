using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;
using Domain.Events;

using Infrastructure.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

internal sealed partial class GenerateQuizJob(
    GenerateQuiz generateQuiz,
    IApplicationDbContext dbContext,
    ICreditService creditService,
    IJobStatusService jobStatusService,
    ILogger<GenerateQuizJob> logger
) : IJob
{
    internal const string Name = nameof(GenerateQuizJob);

    public async Task Execute(IJobExecutionContext context)
    {
        var jobData = context.MergedJobDataMap;

        var quizId = (Guid)jobData.Get("QuizId");
        var songs = (Song[])jobData.Get("Songs");
        var ownerId = jobData.Get("OwnerId") as Guid?;

        LogStartingQuizGeneration(logger, quizId, songs.Length);

        // Update generation status to GeneratingQuiz
        await jobStatusService
            .UpdatePhaseAsync(quizId, "GeneratingQuiz")
            .ConfigureAwait(false);

        try
        {
            var quiz = await generateQuiz.GenerateQuizWithIdAsync(quizId, songs, ownerId).ConfigureAwait(false);
            if (quiz.IsFailure)
            {
                LogQuizGenerationFailed(logger, quizId, quiz.ApplicationError.Code, quiz.ApplicationError.Message);
                await FailAndRefundAsync(quizId, ownerId, quiz.ApplicationError.Message).ConfigureAwait(false);
                return;
            }

            // Race guard: the stuck-job sweeper may have flipped this row to Failed and
            // already refunded the credit. Don't persist the quiz in that case — otherwise
            // the user keeps the quiz AND keeps the refunded credit (free quiz).
            var status = await dbContext.QuizGenerationStatuses
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.QuizId == quizId)
                .ConfigureAwait(false);

            if (status is null || status.Phase == GenerationPhase.Failed)
            {
                LogJobAbortedAfterSweep(logger, quizId);
                return;
            }

            quiz.Value.AddDomainEvent(new QuizGeneratedDomainEvent(quiz.Value.Id));
            dbContext.Quizzes.Add(quiz.Value);

            await dbContext.SaveChangesAsync().ConfigureAwait(false);

            // Mark generation as completed (removes the status record)
            await jobStatusService
                .MarkCompletedAsync(quizId)
                .ConfigureAwait(false);

            LogQuizGeneratedSuccessfully(logger, quizId);
        }
#pragma warning disable CA1031 // Catch general exception — this is the job's last line of defence; any leak loses the credit.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogQuizGenerationCrashed(logger, quizId, ex);
            await FailAndRefundAsync(
                quizId,
                ownerId,
                "Quiz generation crashed unexpectedly. Please try again.").ConfigureAwait(false);
            // Don't rethrow: Quartz would retry/log again, and we've already refunded.
        }
    }

    private async Task FailAndRefundAsync(Guid quizId, Guid? ownerId, string errorMessage)
    {
        await jobStatusService
            .MarkFailedAsync(quizId, errorMessage)
            .ConfigureAwait(false);

        if (!ownerId.HasValue)
        {
            return;
        }

        var refundResult = await creditService
            .RefundCreditAsync(ownerId.Value, quizId)
            .ConfigureAwait(false);

        if (refundResult.IsSuccess)
        {
            LogCreditRefunded(logger, ownerId.Value, quizId);
        }
        else
        {
            LogCreditRefundFailed(logger, ownerId.Value, quizId, refundResult.ApplicationError.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting quiz generation for QuizId: {quizId} with {songCount} songs")]
    private static partial void LogStartingQuizGeneration(ILogger logger, Guid quizId, int songCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to generate quiz {quizId}. Error: {errorCode} - {errorMessage}")]
    private static partial void LogQuizGenerationFailed(ILogger logger, Guid quizId, string errorCode, string errorMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Quiz generation job for {quizId} threw an unhandled exception")]
    private static partial void LogQuizGenerationCrashed(ILogger logger, Guid quizId, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Quiz generation job for {quizId} was preempted by the stuck-job sweeper; discarding result to avoid double-credit.")]
    private static partial void LogJobAbortedAfterSweep(ILogger logger, Guid quizId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Successfully generated quiz {quizId}")]
    private static partial void LogQuizGeneratedSuccessfully(ILogger logger, Guid quizId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refunded credit to user {userId} for failed quiz {quizId}")]
    private static partial void LogCreditRefunded(ILogger logger, Guid userId, Guid quizId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to refund credit to user {userId} for quiz {quizId}: {errorMessage}")]
    private static partial void LogCreditRefundFailed(ILogger logger, Guid userId, Guid quizId, string errorMessage);
}