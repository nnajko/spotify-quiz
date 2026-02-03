using Domain.Entities;

namespace Application.Abstractions.Interfaces;

public interface IJobTrigger
{
    Task<string> TriggerGenerateQuizJob(Guid quizId, Song[] songs);
}