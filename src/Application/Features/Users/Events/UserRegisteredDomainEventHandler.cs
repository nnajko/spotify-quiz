using Domain.Events;

using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Application.Features.Users.Events;

/// <summary>
/// Handles the UserRegisteredDomainEvent.
/// Note: Welcome credit granting and welcome email sending now happen
/// in VerifyEmailCommand after email verification, not on registration.
/// </summary>
internal sealed partial class UserRegisteredDomainEventHandler(
    ILogger<UserRegisteredDomainEventHandler> logger
) : IDomainEventHandler<UserRegisteredDomainEvent>
{
    public Task Handle(UserRegisteredDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        LogUserRegistered(domainEvent.UserId);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} registered")]
    private partial void LogUserRegistered(Guid userId);
}