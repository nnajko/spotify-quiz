using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizScores.Queries;

/// <summary>Top scores for an approved quiz, plus the current user's own entry.</summary>
public sealed record GetQuizLeaderboardQuery(Guid QuizId, int Top = 10) : IQuery<QuizLeaderboardDto>;

internal sealed class GetQuizLeaderboardQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetQuizLeaderboardQuery, QuizLeaderboardDto>
{
    private const int MaxTop = 50;

    public async Task<Result<QuizLeaderboardDto>> Handle(GetQuizLeaderboardQuery query, CancellationToken cancellationToken = default)
    {
        var isApproved = await context.Quizzes
            .AsNoTracking()
            .AnyAsync(q => q.Id == query.QuizId && q.PublicationStatus == PublicationStatus.Approved, cancellationToken)
            .ConfigureAwait(false);
        if (!isApproved)
        {
            return Result.Failure<QuizLeaderboardDto>(QuizErrors.NotFound);
        }

        var scores = context.QuizScores.AsNoTracking().Where(s => s.QuizId == query.QuizId);

        var top = await scores
            .OrderByDescending(s => s.Points)
            .ThenBy(s => s.AchievedAt)
            .Take(Math.Clamp(query.Top, 1, MaxTop))
            .Select(s => new
            {
                s.UserId,
                s.Points,
                s.MaxPoints,
                s.AchievedAt,
                s.User!.Username,
                s.User.FirstName,
                s.User.LastName
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var totalPlayers = await scores.CountAsync(cancellationToken).ConfigureAwait(false);

        // Competition ranking ("1, 2, 2, 4"): equal points share a rank.
        var entries = new List<QuizLeaderboardEntryDto>(top.Count);
        for (var i = 0; i < top.Count; i++)
        {
            var row = top[i];
            var rank = i > 0 && top[i - 1].Points == row.Points ? entries[i - 1].Rank : i + 1;
            entries.Add(new QuizLeaderboardEntryDto
            {
                Rank = rank,
                DisplayName = LeaderboardNames.For(row.Username, row.FirstName, row.LastName),
                Points = row.Points,
                MaxPoints = row.MaxPoints,
                AchievedAt = row.AchievedAt,
                IsCurrentUser = currentUser.UserId == row.UserId
            });
        }

        QuizLeaderboardEntryDto? me = entries.FirstOrDefault(e => e.IsCurrentUser);
        if (me is null && currentUser.UserId is { } userId)
        {
            var mine = await scores
                .Where(s => s.UserId == userId)
                .Select(s => new { s.Points, s.MaxPoints, s.AchievedAt, s.User!.Username, s.User.FirstName, s.User.LastName })
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (mine is not null)
            {
                var better = await scores.CountAsync(s => s.Points > mine.Points, cancellationToken).ConfigureAwait(false);
                me = new QuizLeaderboardEntryDto
                {
                    Rank = better + 1,
                    DisplayName = LeaderboardNames.For(mine.Username, mine.FirstName, mine.LastName),
                    Points = mine.Points,
                    MaxPoints = mine.MaxPoints,
                    AchievedAt = mine.AchievedAt,
                    IsCurrentUser = true
                };
            }
        }

        return new QuizLeaderboardDto
        {
            Entries = entries,
            Me = me,
            TotalPlayers = totalPlayers
        };
    }
}
