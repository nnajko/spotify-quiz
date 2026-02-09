using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Credits.Commands;

/// <summary>
/// Mode for credit adjustment.
/// </summary>
public enum CreditAdjustmentMode
{
    /// <summary>Set credits to the specified absolute value.</summary>
    Set,
    
    /// <summary>Adjust credits by the specified amount (positive to add, negative to remove).</summary>
    Adjust
}

/// <summary>
/// Response DTO for admin adjust credits operation.
/// </summary>
public sealed record AdminAdjustCreditsResponse
{
    public required Guid UserId { get; init; }
    public required int PreviousBalance { get; init; }
    public required int NewBalance { get; init; }
    public required int CreditsAdded { get; init; }
    public required int CreditsRemoved { get; init; }
}

/// <summary>
/// Admin-only command to adjust a user's credits.
/// Supports both setting an absolute value and adjusting by a delta.
/// </summary>
public sealed record AdminAdjustCreditsCommand : ICommand<AdminAdjustCreditsResponse>
{
    public required Guid UserId { get; init; }
    public required int Amount { get; init; }
    public required CreditAdjustmentMode Mode { get; init; }
}

internal sealed class AdminAdjustCreditsCommandHandler(
    ICreditService creditService,
    ICurrentUser currentUser,
    IApplicationDbContext context
) : ICommandHandler<AdminAdjustCreditsCommand, AdminAdjustCreditsResponse>
{
    public async Task<Result<AdminAdjustCreditsResponse>> Handle(
        AdminAdjustCreditsCommand command,
        CancellationToken cancellationToken = default)
    {
        // Only admins can adjust credits
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<AdminAdjustCreditsResponse>(UserErrors.NotAuthorized);
        }

        // Verify the target user exists
        var userExists = await context.Users
            .AnyAsync(u => u.Id == command.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (!userExists)
        {
            return Result.Failure<AdminAdjustCreditsResponse>(UserErrors.NotFound);
        }

        // Get current balance
        var currentBalance = await creditService
            .GetAvailableCreditsAsync(command.UserId, cancellationToken)
            .ConfigureAwait(false);

        int targetBalance;
        int delta;

        if (command.Mode == CreditAdjustmentMode.Set)
        {
            // Set to absolute value
            if (command.Amount < 0)
            {
                return Result.Failure<AdminAdjustCreditsResponse>(
                    new ApplicationError("InvalidAmount", "Amount cannot be negative when setting credits"));
            }
            
            targetBalance = command.Amount;
            delta = targetBalance - currentBalance;
        }
        else
        {
            // Adjust by delta
            delta = command.Amount;
            targetBalance = currentBalance + delta;
            
            if (targetBalance < 0)
            {
                return Result.Failure<AdminAdjustCreditsResponse>(
                    new ApplicationError("InsufficientCredits", $"Cannot remove {Math.Abs(delta)} credits. User only has {currentBalance} credits."));
            }
        }

        int creditsAdded = 0;
        int creditsRemoved = 0;

        if (delta > 0)
        {
            // Add credits
            for (int i = 0; i < delta; i++)
            {
                var result = await creditService
                    .GrantCreditAsync(command.UserId, "admin_grant", null, cancellationToken)
                    .ConfigureAwait(false);

                if (!result.IsSuccess)
                {
                    return Result.Failure<AdminAdjustCreditsResponse>(result.ApplicationError);
                }
                
                creditsAdded++;
            }
        }
        else if (delta < 0)
        {
            // Remove credits
            var removeResult = await creditService
                .RemoveCreditsAsync(command.UserId, Math.Abs(delta), cancellationToken)
                .ConfigureAwait(false);

            if (!removeResult.IsSuccess)
            {
                return Result.Failure<AdminAdjustCreditsResponse>(removeResult.ApplicationError);
            }
            
            creditsRemoved = removeResult.Value;
        }

        // Get final balance to confirm
        var newBalance = await creditService
            .GetAvailableCreditsAsync(command.UserId, cancellationToken)
            .ConfigureAwait(false);

        return new AdminAdjustCreditsResponse
        {
            UserId = command.UserId,
            PreviousBalance = currentBalance,
            NewBalance = newBalance,
            CreditsAdded = creditsAdded,
            CreditsRemoved = creditsRemoved
        };
    }
}
