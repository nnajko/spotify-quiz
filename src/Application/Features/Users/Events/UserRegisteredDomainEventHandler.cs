using Application.Common.Interfaces;

using Domain.Events;

using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Application.Features.Users.Events;

internal sealed partial class UserRegisteredDomainEventHandler(
    ICreditService creditService,
    ILogger<UserRegisteredDomainEventHandler> logger
) : IDomainEventHandler<UserRegisteredDomainEvent>
{
    private const string RegistrationBonusSource = "registration_bonus";

    public async Task Handle(UserRegisteredDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        // Grant new user their welcome bonus credit
        var result = await creditService
            .GrantCreditAsync(domainEvent.UserId, RegistrationBonusSource, ct: cancellationToken)
            .ConfigureAwait(false);

        if (result.IsSuccess)
        {
            LogWelcomeBonusGranted(result.Value.Id, domainEvent.UserId);
        }
        else
        {
            LogWelcomeBonusFailed(domainEvent.UserId, result.ApplicationError.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted welcome bonus credit {CreditId} to new user {UserId}")]
    private partial void LogWelcomeBonusGranted(Guid creditId, Guid userId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to grant welcome bonus credit to new user {UserId}: {Error}")]
    private partial void LogWelcomeBonusFailed(Guid userId, string error);
}