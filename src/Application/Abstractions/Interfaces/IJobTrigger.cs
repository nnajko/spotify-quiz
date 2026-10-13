using Application.Common.Models;

using Domain.Entities;

namespace Application.Abstractions.Interfaces;

public interface IJobTrigger
{
    /// <param name="rounds">Optional fixed rounds (one per playlist); null lets the AI group the songs.</param>
    Task<string> TriggerGenerateQuizJob(Guid quizId, Song[] songs, Guid? ownerId, QuizRound[]? rounds = null);

    /// <param name="rounds">Optional fixed rounds, forwarded to quiz generation.</param>
    Task<string> TriggerUpdateSongsAndGenerateQuizJob(Guid quizId, Guid[] songIds, Guid? ownerId, QuizRound[]? rounds = null);

    Task TriggerBackfillSongPreviewsJob();
}