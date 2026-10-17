using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;
using Domain.Enums;
using Domain.Events;

using Infrastructure.Data;
using Infrastructure.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Quartz;

namespace Infrastructure.Jobs;

internal sealed partial class GenerateQuizJob(
    GenerateQuiz generateQuiz,
    ApplicationDbContext dbContext,
    ICreditService creditService,
    IJobStatusService jobStatusService,
    ICacheInvalidationService cacheInvalidation,
    Application.Features.Quizzes.IQuizReadyNotifier quizReadyNotifier,
    TimeProvider timeProvider,
    ILogger<GenerateQuizJob> logger
) : IJob
{
    internal const string Name = nameof(GenerateQuizJob);

    /// <summary>Set (with the question count) for trivia quizzes, which have a topic instead of songs.</summary>
    internal const string TriviaTopicKey = "TriviaTopic";
    internal const string TriviaQuestionCountKey = "TriviaQuestionCount";

    private static readonly GenerationPhase[] ActivePhases =
    [
        GenerationPhase.Queued,
        GenerationPhase.ProcessingSongs,
        GenerationPhase.GeneratingQuiz
    ];

    public async Task Execute(IJobExecutionContext context)
    {
        var jobData = context.MergedJobDataMap;

        var quizId = (Guid)jobData.Get("QuizId");
        var triviaTopic = jobData.Get(TriviaTopicKey) as string;
        var songs = triviaTopic is null ? (Song[])jobData.Get("Songs") : [];
        var ownerId = jobData.Get("OwnerId") as Guid?;
        var rounds = jobData.Get("Rounds") as QuizRound[];
        var style = QuizStyleJobData.Read(jobData);
        var sourcePlaylistIds = jobData.Get("SourcePlaylists") as string;
        var extras = QuizGenerationExtrasJobData.Read(jobData);

        LogStartingQuizGeneration(logger, quizId, triviaTopic is null ? songs.Length : (int)jobData.Get(TriviaQuestionCountKey));

        var saved = false;
        try
        {
            // Returns false if the sweeper already failed this generation (and refunded).
            var active = await jobStatusService
                .UpdatePhaseAsync(quizId, "GeneratingQuiz")
                .ConfigureAwait(false);

            if (!active)
            {
                LogJobAbortedAfterSweep(logger, quizId);
                return;
            }

            var quiz = triviaTopic is null
                ? await generateQuiz.GenerateQuizWithIdAsync(quizId, songs, ownerId, rounds, style, sourcePlaylistIds, extras).ConfigureAwait(false)
                : await generateQuiz.GenerateTriviaQuizWithIdAsync(quizId, triviaTopic, (int)jobData.Get(TriviaQuestionCountKey), ownerId, style, extras).ConfigureAwait(false);
            if (quiz.IsFailure)
            {
                LogQuizGenerationFailed(logger, quizId, quiz.ApplicationError.Code, quiz.ApplicationError.Message);
                await FailAndRefundAsync(quizId, ownerId, quiz.ApplicationError.Message).ConfigureAwait(false);
                return;
            }

            // Claim the status row and save the quiz in one transaction. Deleting the row only if
            // it is still active locks it, so a concurrent sweeper either fails it first (we
            // abort and discard the quiz) or finds it gone (no refund). Either way the user
            // never ends up with both the quiz and the refunded credit.
            var transaction = await dbContext.Database.BeginTransactionAsync().ConfigureAwait(false);
            await using (transaction.ConfigureAwait(false))
            {
                var claimed = await dbContext.QuizGenerationStatuses
                    .Where(s => s.QuizId == quizId && ActivePhases.Contains(s.Phase))
                    .ExecuteDeleteAsync()
                    .ConfigureAwait(false);

                if (claimed == 0)
                {
                    LogJobAbortedAfterSweep(logger, quizId);
                    return;
                }

                quiz.Value.AddDomainEvent(new QuizGeneratedDomainEvent(quiz.Value.Id));
                await AdminGenerationOutcome.ApplyAsync(dbContext, quiz.Value, extras, timeProvider.GetUtcNow()).ConfigureAwait(false);
                dbContext.Quizzes.Add(quiz.Value);

                await dbContext.SaveChangesAsync().ConfigureAwait(false);
                await transaction.CommitAsync().ConfigureAwait(false);
                saved = true;
            }

            LogQuizGeneratedSuccessfully(logger, quizId);

            // An admin generation published straight away shows up on the public lists and season
            // pages right now; ordinary generations are private drafts and don't touch them.
            if (quiz.Value.IsPublic)
            {
                cacheInvalidation.InvalidateQuiz(quiz.Value);
            }

            await NotifyOwnerAsync(quiz.Value, ownerId, extras).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Catch general exception — this is the job's last line of defence; any leak loses the credit.
        catch (Exception ex) when (!saved)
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

    /// <summary>Best effort: a failed email must never fail a quiz that is already saved.</summary>
    private async Task NotifyOwnerAsync(Quiz quiz, Guid? ownerId, QuizGenerationExtras? extras)
    {
        try
        {
            await quizReadyNotifier.NotifyAsync(quiz.Id, quiz.Title, ownerId, extras).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Notification is a side effect; the quiz is saved either way.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogQuizReadyNotificationFailed(logger, quiz.Id, ex);
        }
    }

    private Task FailAndRefundAsync(Guid quizId, Guid? ownerId, string errorMessage) =>
        QuizGenerationFailure.FailAndRefundAsync(jobStatusService, creditService, logger, quizId, ownerId, errorMessage);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting quiz generation for QuizId: {quizId} with {songCount} songs")]
    private static partial void LogStartingQuizGeneration(ILogger logger, Guid quizId, int songCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to generate quiz {quizId}. Error: {errorCode} - {errorMessage}")]
    private static partial void LogQuizGenerationFailed(ILogger logger, Guid quizId, string errorCode, string errorMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Quiz generation job for {quizId} threw an unhandled exception")]
    private static partial void LogQuizGenerationCrashed(ILogger logger, Guid quizId, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Quiz generation job for {quizId} was preempted by the stuck-job sweeper (or its status is gone); discarding result to avoid double-credit.")]
    private static partial void LogJobAbortedAfterSweep(ILogger logger, Guid quizId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not notify the owner that quiz {quizId} is ready")]
    private static partial void LogQuizReadyNotificationFailed(ILogger logger, Guid quizId, Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Successfully generated quiz {quizId}")]
    private static partial void LogQuizGeneratedSuccessfully(ILogger logger, Guid quizId);
}