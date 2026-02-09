namespace Domain.Enums;

public enum GenerationPhase
{
    Queued = 0,
    ProcessingSongs = 1,
    GeneratingQuiz = 2,
    Completed = 3,
    Failed = 4
}
