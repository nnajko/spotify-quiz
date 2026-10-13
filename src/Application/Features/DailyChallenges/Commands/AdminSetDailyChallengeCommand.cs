using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.DailyChallenges.Commands;

/// <summary>
/// Admin override: pick the five songs for today or a future day. Not allowed once anyone has
/// started that day's challenge, so every player always plays the same songs.
/// </summary>
public sealed record AdminSetDailyChallengeCommand : ICommand
{
    public required DateOnly Date { get; init; }
    public required IReadOnlyList<Guid> SongIds { get; init; }
}

internal sealed class AdminSetDailyChallengeCommandValidator : AbstractValidator<AdminSetDailyChallengeCommand>
{
    public AdminSetDailyChallengeCommandValidator()
    {
        RuleFor(x => x.SongIds)
            .NotNull()
            .Must(ids => ids.Count == DailyChallenge.SongCount && ids.Distinct().Count() == DailyChallenge.SongCount)
            .WithMessage($"Exactly {DailyChallenge.SongCount} different songs are required.");
    }
}

internal sealed class AdminSetDailyChallengeCommandHandler(
    IApplicationDbContext context,
    TimeProvider timeProvider
) : ICommandHandler<AdminSetDailyChallengeCommand>
{
    public async Task<Result> Handle(AdminSetDailyChallengeCommand command, CancellationToken cancellationToken = default)
    {
        var today = DailyChallengeCalendar.StockholmDate(timeProvider.GetUtcNow());
        if (command.Date < today)
        {
            return Result.Failure(DailyChallengeErrors.DateInPast);
        }

        var ids = command.SongIds.ToArray();
        var validSongs = await context.Songs
            .AsNoTracking()
            .CountAsync(s => ids.Contains(s.Id) && s.PreviewUrl != null && s.PreviewUrl != "", cancellationToken)
            .ConfigureAwait(false);
        if (validSongs != DailyChallenge.SongCount)
        {
            return Result.Failure(DailyChallengeErrors.InvalidSongs);
        }

        var existing = await context.DailyChallenges
            .Include(c => c.Songs)
            .FirstOrDefaultAsync(c => c.Date == command.Date, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            context.DailyChallenges.Add(DailyChallengeStore.Build(command.Date, command.SongIds, isOverridden: true));
        }
        else
        {
            var hasPlayers = await context.DailyChallengeResults
                .AnyAsync(r => r.DailyChallengeId == existing.Id, cancellationToken)
                .ConfigureAwait(false);
            if (hasPlayers)
            {
                return Result.Failure(DailyChallengeErrors.AlreadyPlayed);
            }

            context.DailyChallengeSongs.RemoveRange(existing.Songs);
            for (var i = 0; i < command.SongIds.Count; i++)
            {
                context.DailyChallengeSongs.Add(new DailyChallengeSong
                {
                    DailyChallengeId = existing.Id,
                    SongId = command.SongIds[i],
                    Position = i + 1
                });
            }

            existing.IsOverridden = true;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
