using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.Previews;
using Application.Features.Quizzes.Queries;

using SharedKernel;

namespace Application.Features.LiveGames;

/// <summary>
/// Loads a quiz the current user may see (same rules as <see cref="GetQuizQuery"/>), refreshes
/// expiring preview links and turns it into the questions of a live game round.
/// </summary>
internal static class LiveGameRoundLoader
{
    public static async Task<Result<LiveGameRound>> LoadAsync(
        IQueryHandler<GetQuizQuery, QuizDto> getQuiz,
        IPreviewRefresher previewRefresher,
        DateTimeOffset now,
        Guid quizId,
        CancellationToken cancellationToken)
    {
        var quizResult = await getQuiz.Handle(new GetQuizQuery { Id = quizId }, cancellationToken).ConfigureAwait(false);
        if (quizResult.IsFailure)
        {
            return Result.Failure<LiveGameRound>(quizResult.ApplicationError);
        }

        // Some stored preview links (Deezer) expire; swap them for fresh ones before the round starts
        var quiz = await QuizPreviewRefresh
            .ApplyAsync(quizResult.Value, previewRefresher, now, cancellationToken)
            .ConfigureAwait(false);

        // Flattened in the same order the host page renders (QuizDto sections/questions are pre-sorted).
        var mode = LiveGameQuestionFactory.ResolveMode(quiz);
        var questions = LiveGameQuestionFactory.Build(quiz, mode);
        if (questions.IsFailure)
        {
            return Result.Failure<LiveGameRound>(questions.ApplicationError);
        }

        return new LiveGameRound(
            quiz.Id,
            quiz.Title,
            questions.Value,
            quiz.DecisiveQuestion,
            quiz.DecisiveAnswer,
            quiz.IsPublic,
            mode);
    }
}
