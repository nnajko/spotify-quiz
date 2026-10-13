using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.DailyChallenges.Commands;

/// <summary>
/// Removes a stored challenge for today or a future day so it is picked automatically again on
/// first access. Not allowed once anyone has started it.
/// </summary>
public sealed record AdminClearDailyChallengeCommand(DateOnly Date) : ICommand;

internal sealed class AdminClearDailyChallengeCommandHandler(
    IApplicationDbContext context,
    TimeProvider timeProvider
) : ICommandHandler<AdminClearDailyChallengeCommand>
{
    public async Task<Result> Handle(AdminClearDailyChallengeCommand command, CancellationToken cancellationToken = default)
    {
        var today = DailyChallengeCalendar.StockholmDate(timeProvider.GetUtcNow());
        if (command.Date < today)
        {
            return Result.Failure(DailyChallengeErrors.DateInPast);
        }

        var existing = await context.DailyChallenges
            .FirstOrDefaultAsync(c => c.Date == command.Date, cancellationToken)
            .ConfigureAwait(false);
        if (existing is null)
        {
            return Result.Failure(DailyChallengeErrors.NotFound);
        }

        var hasPlayers = await context.DailyChallengeResults
            .AnyAsync(r => r.DailyChallengeId == existing.Id, cancellationToken)
            .ConfigureAwait(false);
        if (hasPlayers)
        {
            return Result.Failure(DailyChallengeErrors.AlreadyPlayed);
        }

        context.DailyChallenges.Remove(existing);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
