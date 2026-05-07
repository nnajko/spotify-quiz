using Domain.Entities;

namespace Application.Abstractions.Interfaces;

public interface IJobTrigger
{
    Task<string> TriggerGenerateQuizJob(Guid quizId, Song[] songs, Guid? ownerId);

    Task<string> TriggerUpdateSongsAndGenerateQuizJob(Guid quizId, Guid[] songIds, Guid? ownerId);

    Task TriggerBackfillSongPreviewsJob();
}