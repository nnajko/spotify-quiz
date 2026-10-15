using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Features.DailyChallenges;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.AdminStats.Queries;

public sealed record AdminStatsTotalsDto
{
    public required int Users { get; init; }
    public required int VerifiedUsers { get; init; }
    public required int Quizzes { get; init; }
    public required int PublishedQuizzes { get; init; }
    public required int PendingReview { get; init; }
    public required int OpenReports { get; init; }
    public required int UnreadMessages { get; init; }
    public required int Songs { get; init; }
    public required int Plays { get; init; }
    public required int DailyPlayersToday { get; init; }
    public required int CreditsPurchased { get; init; }
}

public sealed record AdminStatsPeriodTotalsDto
{
    public required int Signups { get; init; }
    public required int QuizzesCreated { get; init; }
    public required int Plays { get; init; }
    public required decimal RevenueSek { get; init; }
}

public sealed record AdminStatsPeriodDto
{
    public required int Days { get; init; }
    public required int Signups { get; init; }
    public required int QuizzesCreated { get; init; }
    public required int Plays { get; init; }
    public required decimal RevenueSek { get; init; }
    public required AdminStatsPeriodTotalsDto Previous { get; init; }
}

public sealed record AdminStatsSeriesPointDto
{
    /// <summary>Swedish calendar date, serialized as "YYYY-MM-DD".</summary>
    public required DateOnly Date { get; init; }
    public required int Signups { get; init; }
    public required int QuizzesCreated { get; init; }
    public required int Plays { get; init; }
    public required int DailyPlayers { get; init; }
    public required decimal RevenueSek { get; init; }
}

public sealed record AdminRecentUserDto
{
    public required Guid Id { get; init; }
    public required string DisplayName { get; init; }
    public required string Email { get; init; }
    public required DateTimeOffset CreatedOnUtc { get; init; }
    public required bool EmailVerified { get; init; }
}

public sealed record AdminRecentQuizDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public string? OwnerDisplayName { get; init; }
    public required PublicationStatus PublicationStatus { get; init; }
    public required DateTimeOffset CreatedOnUtc { get; init; }
}

public sealed record AdminStatsDto
{
    public required AdminStatsTotalsDto Totals { get; init; }
    public required AdminStatsPeriodDto Period { get; init; }
    public required IReadOnlyList<AdminStatsSeriesPointDto> Series { get; init; }
    public required IReadOnlyList<AdminRecentUserDto> RecentUsers { get; init; }
    public required IReadOnlyList<AdminRecentQuizDto> RecentQuizzes { get; init; }
}

/// <summary>
/// Key numbers and daily series for the admin overview. Days follow Swedish time, like the
/// daily challenge; the current period ends today and the previous period is the same number
/// of days right before it.
/// </summary>
public sealed record GetAdminStatsQuery : IQuery<AdminStatsDto>
{
    public static readonly IReadOnlyList<int> AllowedDays = [7, 30, 90];

    public int Days { get; init; } = 30;
}

internal sealed class GetAdminStatsQueryHandler(
    IApplicationDbContext context,
    TimeProvider timeProvider,
    ICacheService cacheService
) : IQueryHandler<GetAdminStatsQuery, AdminStatsDto>
{
    // The dashboard runs about 18 queries; a short cache keeps reloads and tab switches cheap.
    // The sidebar badges come from their own uncached endpoint, so to-do counts stay live there.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);
    private const int RecentCount = 5;
    private const string SekCurrency = "sek";

    public async Task<Result<AdminStatsDto>> Handle(GetAdminStatsQuery query, CancellationToken cancellationToken = default)
    {
        if (!GetAdminStatsQuery.AllowedDays.Contains(query.Days))
        {
            return Result.Failure<AdminStatsDto>(new ApplicationError(
                "AdminStats.InvalidDays", "Days must be 7, 30 or 90."));
        }

        var cacheKey = CacheKeys.AdminStats(query.Days);
        if (cacheService.GetValue<AdminStatsDto>(cacheKey) is { } cached)
        {
            return cached;
        }

        var now = timeProvider.GetUtcNow();
        var today = DailyChallengeCalendar.StockholmDate(now);
        var days = query.Days;
        var periodStart = today.AddDays(-(days - 1));
        var previousStart = periodStart.AddDays(-days);

        // Fetch only the timestamps inside both periods (one column, bounded window) and bucket
        // them by Swedish date in memory: date truncation in a fixed non-UTC zone doesn't
        // translate the same way on every provider. Two extra days cover the UTC offset.
        var since = now.AddDays(-(2 * days + 2));

        var signupTimes = await context.Users.AsNoTracking()
            .Where(u => u.CreatedOnUtc >= since)
            .Select(u => u.CreatedOnUtc)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var quizTimes = await context.Quizzes.AsNoTracking()
            .Where(q => q.Created >= since)
            .Select(q => q.Created)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var playTimes = await context.QuizPlaySessions.AsNoTracking()
            .Where(p => p.StartedAt >= since)
            .Select(p => p.StartedAt)
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var dailyPlayersByDate = await context.DailyChallengeResults.AsNoTracking()
            .Where(r => r.ChallengeDate >= previousStart)
            .GroupBy(r => r.ChallengeDate)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Date, x => x.Count, cancellationToken).ConfigureAwait(false);

        var purchases = await context.ProcessedStripeEvents.AsNoTracking()
            .Where(e => e.ProcessedAt >= since && e.AmountTotal != null)
            .Select(e => new { e.ProcessedAt, e.AmountTotal, e.Currency })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var signupsByDate = CountByDate(signupTimes);
        var quizzesByDate = CountByDate(quizTimes);
        var playsByDate = CountByDate(playTimes);
        var revenueByDate = purchases
            .Where(p => p.Currency is null || string.Equals(p.Currency, SekCurrency, StringComparison.OrdinalIgnoreCase))
            .GroupBy(p => DailyChallengeCalendar.StockholmDate(p.ProcessedAt))
            .ToDictionary(g => g.Key, g => g.Sum(p => p.AmountTotal!.Value) / 100m);

        var series = new List<AdminStatsSeriesPointDto>(days);
        for (var date = periodStart; date <= today; date = date.AddDays(1))
        {
            series.Add(new AdminStatsSeriesPointDto
            {
                Date = date,
                Signups = signupsByDate.GetValueOrDefault(date),
                QuizzesCreated = quizzesByDate.GetValueOrDefault(date),
                Plays = playsByDate.GetValueOrDefault(date),
                DailyPlayers = dailyPlayersByDate.GetValueOrDefault(date),
                RevenueSek = revenueByDate.GetValueOrDefault(date)
            });
        }

        bool InPrevious(DateOnly date) => date >= previousStart && date < periodStart;

        var period = new AdminStatsPeriodDto
        {
            Days = days,
            Signups = series.Sum(p => p.Signups),
            QuizzesCreated = series.Sum(p => p.QuizzesCreated),
            Plays = series.Sum(p => p.Plays),
            RevenueSek = series.Sum(p => p.RevenueSek),
            Previous = new AdminStatsPeriodTotalsDto
            {
                Signups = signupsByDate.Where(x => InPrevious(x.Key)).Sum(x => x.Value),
                QuizzesCreated = quizzesByDate.Where(x => InPrevious(x.Key)).Sum(x => x.Value),
                Plays = playsByDate.Where(x => InPrevious(x.Key)).Sum(x => x.Value),
                RevenueSek = revenueByDate.Where(x => InPrevious(x.Key)).Sum(x => x.Value)
            }
        };

        var totals = new AdminStatsTotalsDto
        {
            Users = await context.Users.CountAsync(cancellationToken).ConfigureAwait(false),
            VerifiedUsers = await context.Users.CountAsync(u => u.EmailVerifiedOnUtc != null, cancellationToken).ConfigureAwait(false),
            Quizzes = await context.Quizzes.CountAsync(cancellationToken).ConfigureAwait(false),
            PublishedQuizzes = await context.Quizzes.CountAsync(q => q.PublicationStatus == PublicationStatus.Approved, cancellationToken).ConfigureAwait(false),
            PendingReview = await context.Quizzes.CountAsync(q => q.PublicationStatus == PublicationStatus.PendingApproval, cancellationToken).ConfigureAwait(false),
            OpenReports = await context.QuizReports.CountAsync(r => r.Status == QuizReportStatus.Open, cancellationToken).ConfigureAwait(false),
            UnreadMessages = await context.ContactMessages.CountAsync(m => !m.IsRead, cancellationToken).ConfigureAwait(false),
            Songs = await context.Songs.CountAsync(cancellationToken).ConfigureAwait(false),
            Plays = await context.QuizPlaySessions.CountAsync(cancellationToken).ConfigureAwait(false),
            DailyPlayersToday = dailyPlayersByDate.GetValueOrDefault(today),
            CreditsPurchased = await context.ProcessedStripeEvents.SumAsync(e => e.CreditsGranted, cancellationToken).ConfigureAwait(false)
        };

        var recentUsers = await context.Users.AsNoTracking()
            .OrderByDescending(u => u.CreatedOnUtc)
            .Take(RecentCount)
            .Select(u => new AdminRecentUserDto
            {
                Id = u.Id,
                DisplayName = (u.FirstName + " " + u.LastName).Trim(),
                Email = u.Email,
                CreatedOnUtc = u.CreatedOnUtc,
                EmailVerified = u.EmailVerifiedOnUtc != null
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var recentQuizzes = await context.Quizzes.AsNoTracking()
            .OrderByDescending(q => q.Created)
            .Take(RecentCount)
            .Select(q => new AdminRecentQuizDto
            {
                Id = q.Id,
                Title = q.Title,
                OwnerDisplayName = q.Owner == null ? null : (q.Owner.FirstName + " " + q.Owner.LastName).Trim(),
                PublicationStatus = q.PublicationStatus,
                CreatedOnUtc = q.Created
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);

        var stats = new AdminStatsDto
        {
            Totals = totals,
            Period = period,
            Series = series,
            RecentUsers = recentUsers,
            RecentQuizzes = recentQuizzes
        };

        cacheService.SetValue(cacheKey, stats, CacheDuration);
        return stats;
    }

    private static Dictionary<DateOnly, int> CountByDate(IEnumerable<DateTimeOffset> instants) =>
        instants
            .GroupBy(DailyChallengeCalendar.StockholmDate)
            .ToDictionary(g => g.Key, g => g.Count());
}
