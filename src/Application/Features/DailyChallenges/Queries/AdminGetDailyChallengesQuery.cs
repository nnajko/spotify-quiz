using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.DailyChallenges.Queries;

/// <summary>Admin overview of recent and upcoming daily challenges (default: 7 days back, 14 ahead).</summary>
public sealed record AdminGetDailyChallengesQuery(int DaysBack = 7, int DaysAhead = 14) : IQuery<IReadOnlyList<AdminDailyChallengeDayDto>>;

internal sealed class AdminGetDailyChallengesQueryHandler(
    IApplicationDbContext context,
    TimeProvider timeProvider
) : IQueryHandler<AdminGetDailyChallengesQuery, IReadOnlyList<AdminDailyChallengeDayDto>>
{
    private const int MaxRange = 60;

    public async Task<Result<IReadOnlyList<AdminDailyChallengeDayDto>>> Handle(AdminGetDailyChallengesQuery query, CancellationToken cancellationToken = default)
    {
        var today = DailyChallengeCalendar.StockholmDate(timeProvider.GetUtcNow());
        var from = today.AddDays(-Math.Clamp(query.DaysBack, 0, MaxRange));
        var to = today.AddDays(Math.Clamp(query.DaysAhead, 0, MaxRange));

        var challenges = await context.DailyChallenges
            .AsNoTracking()
            .Where(c => c.Date >= from && c.Date <= to)
            .Select(c => new
            {
                c.Id,
                c.Date,
                c.Number,
                c.IsOverridden,
                Songs = c.Songs
                    .OrderBy(s => s.Position)
                    .Select(s => new AdminDailyChallengeSongDto
                    {
                        Position = s.Position,
                        SongId = s.SongId,
                        Artist = s.Song!.Artist,
                        Title = s.Song.Title
                    })
                    .ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var ids = challenges.Select(c => c.Id).ToList();
        var playerCounts = await context.DailyChallengeResults
            .AsNoTracking()
            .Where(r => ids.Contains(r.DailyChallengeId))
            .GroupBy(r => r.DailyChallengeId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken)
            .ConfigureAwait(false);

        var byDate = challenges.ToDictionary(c => c.Date);
        var days = new List<AdminDailyChallengeDayDto>();
        for (var date = to; date >= from; date = date.AddDays(-1))
        {
            if (byDate.TryGetValue(date, out var c))
            {
                var players = playerCounts.GetValueOrDefault(c.Id);
                days.Add(new AdminDailyChallengeDayDto
                {
                    Date = date,
                    Number = c.Number,
                    Exists = true,
                    IsOverridden = c.IsOverridden,
                    PlayerCount = players,
                    CanEdit = date >= today && players == 0,
                    Songs = c.Songs
                });
            }
            else
            {
                days.Add(new AdminDailyChallengeDayDto
                {
                    Date = date,
                    Number = DailyChallengeCalendar.NumberFor(date),
                    Exists = false,
                    IsOverridden = false,
                    PlayerCount = 0,
                    CanEdit = date >= today,
                    Songs = []
                });
            }
        }

        return days;
    }
}
