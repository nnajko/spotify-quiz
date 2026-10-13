using Application.Common.Models;

using Domain.Entities;
using Domain.Enums;

namespace Application.Abstractions.Interfaces;

public interface IJobTrigger
{
    /// <param name="rounds">Optional fixed rounds (one per playlist); null lets the AI group the songs.</param>
    /// <param name="style">Question style for the AI.</param>
    Task<string> TriggerGenerateQuizJob(Guid quizId, Song[] songs, Guid? ownerId, QuizRound[]? rounds = null, QuizStyle style = QuizStyle.Classic);

    /// <param name="rounds">Optional fixed rounds, forwarded to quiz generation.</param>
    /// <param name="style">Question style, forwarded to quiz generation.</param>
    Task<string> TriggerUpdateSongsAndGenerateQuizJob(Guid quizId, Guid[] songIds, Guid? ownerId, QuizRound[]? rounds = null, QuizStyle style = QuizStyle.Classic);

    Task TriggerBackfillSongPreviewsJob();
}