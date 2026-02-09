using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Credits.Commands;

/// <summary>
/// Response DTO for admin grant credit operation.
/// </summary>
public sealed record AdminGrantCreditResponse
{
    public required Guid CreditId { get; init; }
    public required Guid UserId { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public required string Source { get; init; }
}

/// <summary>
/// Admin-only command to grant a credit to a user.
/// </summary>
public sealed record AdminGrantCreditCommand : ICommand<AdminGrantCreditResponse>
{
    public required Guid UserId { get; init; }
}

internal sealed class AdminGrantCreditCommandHandler(
    ICreditService creditService,
    ICurrentUser currentUser,
    IApplicationDbContext context
) : ICommandHandler<AdminGrantCreditCommand, AdminGrantCreditResponse>
{
    public async Task<Result<AdminGrantCreditResponse>> Handle(
        AdminGrantCreditCommand command,
        CancellationToken cancellationToken = default)
    {
        // Only admins can grant credits
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<AdminGrantCreditResponse>(UserErrors.NotAuthorized);
        }

        // Verify the target user exists
        var userExists = await context.Users
            .AnyAsync(u => u.Id == command.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (!userExists)
        {
            return Result.Failure<AdminGrantCreditResponse>(UserErrors.NotFound);
        }

        // Grant the credit
        var creditResult = await creditService
            .GrantCreditAsync(command.UserId, "admin_grant", null, cancellationToken)
            .ConfigureAwait(false);

        if (!creditResult.IsSuccess)
        {
            return Result.Failure<AdminGrantCreditResponse>(creditResult.ApplicationError);
        }

        var credit = creditResult.Value;

        return new AdminGrantCreditResponse
        {
            CreditId = credit.Id,
            UserId = credit.UserId,
            ExpiresAt = credit.ExpiresAt,
            Source = credit.Source
        };
    }
}
