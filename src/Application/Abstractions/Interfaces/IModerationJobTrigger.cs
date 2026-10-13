namespace Application.Abstractions.Interfaces;

/// <summary>
/// Queues an automated moderation review of a quiz as a background job.
/// </summary>
public interface IModerationJobTrigger
{
    Task TriggerQuizReviewAsync(Guid quizId, TimeSpan? delay = null);
}
