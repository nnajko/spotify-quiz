using Application.Common.Models;

using Domain.Entities;
using Domain.Enums;

namespace Application.Abstractions.Interfaces;

public interface IJobTrigger
{
    /// <param name="rounds">Optional fixed rounds (one per playlist); null lets the AI group the songs.</param>
    /// <param name="style">Question style for the AI.</param>
    /// <param name="sourcePlaylistIds">Comma-separated playlist ids the songs came from, stored on the quiz.</param>
    Task<string> TriggerGenerateQuizJob(Guid quizId, Song[] songs, Guid? ownerId, QuizRound[]? rounds = null, QuizStyle style = QuizStyle.Classic, string? sourcePlaylistIds = null, QuizGenerationExtras? extras = null);

    /// <param name="rounds">Optional fixed rounds, forwarded to quiz generation.</param>
    /// <param name="style">Question style, forwarded to quiz generation.</param>
    /// <param name="sourcePlaylistIds">Comma-separated source playlist ids, forwarded to quiz generation.</param>
    Task<string> TriggerUpdateSongsAndGenerateQuizJob(Guid quizId, Guid[] songIds, Guid? ownerId, QuizRound[]? rounds = null, QuizStyle style = QuizStyle.Classic, string? sourcePlaylistIds = null, QuizGenerationExtras? extras = null);

    /// <summary>Generates a trivia quiz (frågesport) on a topic. Runs the same job as music quizzes.</summary>
    Task<string> TriggerGenerateTriviaQuizJob(Guid quizId, string topic, int questionCount, Guid? ownerId, QuizStyle style = QuizStyle.Classic, QuizGenerationExtras? extras = null);

    Task TriggerBackfillSongPreviewsJob();

    Task TriggerRecheckSongYearsJob();
}