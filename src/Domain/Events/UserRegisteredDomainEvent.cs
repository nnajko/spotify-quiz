using SharedKernel;

namespace Domain.Events;

public sealed record UserRegisteredDomainEvent(Guid UserId) : IDomainEvent;
