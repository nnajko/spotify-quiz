using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Events;

using Infrastructure.Services;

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

        var quiz = await generateQuiz.GenerateQuizWithIdAsync(quizId, songs, ownerId).ConfigureAwait(false);
        if (quiz.IsFailure)
        {
            LogQuizGenerationFailed(logger, quizId, quiz.ApplicationError.Code, quiz.ApplicationError.Message);

            // Mark generation as failed
            await jobStatusService
                .MarkFailedAsync(quizId, quiz.ApplicationError.Message)
                .ConfigureAwait(false);

            // Refund the credit if the owner is known
            if (ownerId.HasValue)
            {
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting quiz generation for QuizId: {quizId} with {songCount} songs")]
    private static partial void LogStartingQuizGeneration(ILogger logger, Guid quizId, int songCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to generate quiz {quizId}. Error: {errorCode} - {errorMessage}")]
    private static partial void LogQuizGenerationFailed(ILogger logger, Guid quizId, string errorCode, string errorMessage);

    [LoggerMessage(Level = LogLevel.Information, Message = "Successfully generated quiz {quizId}")]
    private static partial void LogQuizGeneratedSuccessfully(ILogger logger, Guid quizId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Refunded credit to user {userId} for failed quiz {quizId}")]
    private static partial void LogCreditRefunded(ILogger logger, Guid userId, Guid quizId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to refund credit to user {userId} for quiz {quizId}: {errorMessage}")]
    private static partial void LogCreditRefundFailed(ILogger logger, Guid userId, Guid quizId, string errorMessage);
}
