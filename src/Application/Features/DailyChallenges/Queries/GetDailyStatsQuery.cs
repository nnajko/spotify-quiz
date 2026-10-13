using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.DailyChallenges.Queries;

/// <summary>Daily challenge statistics for the logged-in user (anonymous players keep theirs locally).</summary>
public sealed record GetDailyStatsQuery : IQuery<DailyStatsDto>;

internal sealed class GetDailyStatsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    TimeProvider timeProvider
) : IQueryHandler<GetDailyStatsQuery, DailyStatsDto>
{
    public async Task<Result<DailyStatsDto>> Handle(GetDailyStatsQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<DailyStatsDto>(UserErrors.NotAuthorized);
        }

        var completed = await context.DailyChallengeResults
            .AsNoTracking()
            .Where(r => r.UserId == userId && r.CompletedAt != null)
            .Select(r => new { r.ChallengeDate, r.Marks })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var today = DailyChallengeCalendar.StockholmDate(timeProvider.GetUtcNow());
        var dates = completed.Select(r => r.ChallengeDate).ToList();

        var distribution = new int[DailyChallenge.SongCount + 1];
        foreach (var row in completed)
        {
            distribution[row.Marks.Count(m => m == DailyChallengeResult.BothCorrect)]++;
        }

        return new DailyStatsDto
        {
            Played = completed.Count,
            CurrentStreak = DailyStreaks.Current(dates, today),
            MaxStreak = DailyStreaks.Longest(dates),
            Distribution = distribution,
            LastPlayedNumber = dates.Count > 0 ? DailyChallengeCalendar.NumberFor(dates.Max()) : null
        };
    }
}
