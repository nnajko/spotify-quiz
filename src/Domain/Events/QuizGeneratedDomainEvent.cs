using SharedKernel;

namespace Domain.Events;

public sealed record QuizGeneratedDomainEvent(Guid QuizId) : IDomainEvent;
