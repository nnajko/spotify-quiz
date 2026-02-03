using SharedKernel;

namespace Domain.Users;

public sealed record QuizGeneratedDomainEvent(Guid QuizId) : IDomainEvent;