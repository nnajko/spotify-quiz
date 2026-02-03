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
    ILogger<GenerateQuizJob> logger
) : IJob
{
    internal const string Name = nameof(GenerateQuizJob);

    public async Task Execute(IJobExecutionContext context)
    {
        var jobData = context.MergedJobDataMap;

        var quizId = (Guid)jobData.Get("QuizId");
        var songs = (Song[])jobData.Get("Songs");

        LogStartingQuizGeneration(logger, quizId, songs.Length);

        var quiz = await generateQuiz.GenerateQuizWithIdAsync(quizId, songs).ConfigureAwait(false);
        if (quiz.IsFailure)
        {
            LogQuizGenerationFailed(logger, quizId, quiz.ApplicationError.Code, quiz.ApplicationError.Message);
            return;
        }

        quiz.Value.AddDomainEvent(new QuizGeneratedDomainEvent(quiz.Value.Id));
        dbContext.Quizzes.Add(quiz.Value);

        await dbContext.SaveChangesAsync().ConfigureAwait(false);

        LogQuizGeneratedSuccessfully(logger, quizId);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting quiz generation for QuizId: {quizId} with {songCount} songs")]
    private static partial void LogStartingQuizGeneration(ILogger logger, Guid quizId, int songCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to generate quiz {quizId}. Error: {errorCode} - {errorMessage}")]
    private static partial void LogQuizGenerationFailed(ILogger logger, Guid quizId, string errorCode, string errorMessage);

    [LoggerMessage(Level = LogLevel.Information, Message = "Successfully generated quiz {quizId}")]
    private static partial void LogQuizGeneratedSuccessfully(ILogger logger, Guid quizId);
}