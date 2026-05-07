using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizPlays.Queries;

/// <summary>Aggregated analytics for a single quiz, scoped to the owner (or any admin).</summary>
public sealed record QuizAnalyticsDto
{
    public required Guid QuizId { get; init; }

    /// <summary>Total play sessions ever started.</summary>
    public required int TotalPlays { get; init; }

    /// <summary>Sessions that reached the results screen.</summary>
    public required int CompletedPlays { get; init; }

    /// <summary>0–1. Null when no plays exist.</summary>
    public required double? CompletionRate { get; init; }

    /// <summary>Plays in the last 30 days (inclusive of today).</summary>
    public required int PlaysLast30Days { get; init; }

    /// <summary>One row per day for the last 30 days; gaps filled with zero.</summary>
    public required IReadOnlyList<QuizAnalyticsDailyPoint> Daily { get; init; }

    /// <summary>Mode breakdown: solo vs hosted.</summary>
    public required int SoloPlays { get; init; }
    public required int HostedPlays { get; init; }
}

public sealed record QuizAnalyticsDailyPoint
{
    public required DateOnly Date { get; init; }
    public required int Plays { get; init; }
}

public sealed record GetQuizAnalyticsQuery : IQuery<QuizAnalyticsDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class GetQuizAnalyticsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetQuizAnalyticsQuery, QuizAnalyticsDto>
{
    private const int DailyWindowDays = 30;

    public async Task<Result<QuizAnalyticsDto>> Handle(GetQuizAnalyticsQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<QuizAnalyticsDto>(UserErrors.Unauthorized);
        }

        var quiz = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == query.QuizId)
            .Select(q => new { q.Id, q.OwnerId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizAnalyticsDto>(QuizErrors.NotFound);
        }

        // Owner-or-admin gate — analytics is creator-private metadata.
        if (!currentUser.IsAdmin && quiz.OwnerId != currentUser.UserId)
        {
            return Result.Failure<QuizAnalyticsDto>(QuizErrors.NotAuthorized);
        }

        // Aggregate totals in a single query so we don't make four round-trips.
        var totals = await context.QuizPlaySessions
            .AsNoTracking()
            .Where(s => s.QuizId == query.QuizId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Completed = g.Count(s => s.CompletedAt != null),
                Solo = g.Count(s => s.Mode == Domain.Entities.QuizPlayMode.Solo),
                Hosted = g.Count(s => s.Mode == Domain.Entities.QuizPlayMode.Hosted)
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var total = totals?.Total ?? 0;
        var completed = totals?.Completed ?? 0;

        // Plays per day for the last 30 days. We pull the raw StartedAt values within the
        // window and bucket client-side: the 30-day row count is small enough that this
        // beats fighting EF's date-truncation translation (which differs by provider and
        // doesn't round-trip cleanly to DateOnly).
        var sinceUtc = DateTimeOffset.UtcNow.Date.AddDays(-(DailyWindowDays - 1));
        var rawTimestamps = await context.QuizPlaySessions
            .AsNoTracking()
            .Where(s => s.QuizId == query.QuizId && s.StartedAt >= sinceUtc)
            .Select(s => s.StartedAt)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var byDate = rawTimestamps
            .GroupBy(t => DateOnly.FromDateTime(t.UtcDateTime))
            .ToDictionary(g => g.Key, g => g.Count());
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var daily = new List<QuizAnalyticsDailyPoint>(DailyWindowDays);
        for (var i = DailyWindowDays - 1; i >= 0; i--)
        {
            var date = today.AddDays(-i);
            daily.Add(new QuizAnalyticsDailyPoint
            {
                Date = date,
                Plays = byDate.TryGetValue(date, out var count) ? count : 0
            });
        }

        return new QuizAnalyticsDto
        {
            QuizId = query.QuizId,
            TotalPlays = total,
            CompletedPlays = completed,
            CompletionRate = total > 0 ? (double)completed / total : (double?)null,
            PlaysLast30Days = daily.Sum(d => d.Plays),
            Daily = daily,
            SoloPlays = totals?.Solo ?? 0,
            HostedPlays = totals?.Hosted ?? 0
        };
    }
}
