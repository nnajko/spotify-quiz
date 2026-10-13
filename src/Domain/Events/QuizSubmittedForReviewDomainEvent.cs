using SharedKernel;

namespace Domain.Events;

/// <summary>
/// Raised when a quiz enters the approval queue, either by submission or because an approved quiz was edited.
/// </summary>
public sealed record QuizSubmittedForReviewDomainEvent(Guid QuizId) : IDomainEvent;
