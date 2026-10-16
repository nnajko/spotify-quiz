using Application.Common.Models;

using Domain.Entities;
using Domain.Enums;

using SharedKernel;

namespace Application.Common.Interfaces;

public interface IAiService
{
    Task<Result<IReadOnlyList<BatchSongInformationItem>>> GetBatchSongInformationAsync(Song[] songs);

    /// <param name="extras">Optional seasonal theme and admin guidance added to the prompt.</param>
    Task<Result<QuizInformation>> GetQuizInformationAsync(Song[] songs, QuizStyle style = QuizStyle.Classic, QuizPromptExtras? extras = null);

    /// <summary>
    /// Generates a single question + answer for one song, given the surrounding section context
    /// (and optionally the previous Q/A so the AI doesn't repeat itself when re-rolling).
    /// </summary>
    Task<Result<SingleQuestionInformation>> GenerateSingleQuestionAsync(
        Song song,
        string sectionTitle,
        string sectionDescription,
        string? previousQuestion,
        string? previousAnswer,
        QuizStyle style = QuizStyle.Classic);

    /// <summary>Writes a multiple-choice trivia quiz (frågesport) on a user-given topic.</summary>
    Task<Result<TriviaQuizInformation>> GetTriviaQuizAsync(
        string topic,
        int questionCount,
        QuizStyle style = QuizStyle.Classic,
        QuizPromptExtras? extras = null);

    /// <summary>Writes one replacement trivia question for a section, different from the quiz's other questions.</summary>
    Task<Result<TriviaQuestionInformation>> GenerateSingleTriviaQuestionAsync(
        string topic,
        string sectionTitle,
        string? previousQuestion,
        IReadOnlyList<string> otherQuestions,
        QuizStyle style = QuizStyle.Classic);
}