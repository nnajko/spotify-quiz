using Application.Features.DailyChallenges;

using FluentAssertions;

using Xunit;

namespace Application.Tests.Features.DailyChallenges;

public sealed class DailyChallengeCalendarTests
{
    [Fact]
    public void StockholmDate_InWinter_UsesUtcPlusOne()
    {
        // 23:30 UTC on 10 Jan is 00:30 on 11 Jan in Stockholm (CET).
        DailyChallengeCalendar.StockholmDate(new DateTimeOffset(2027, 1, 10, 23, 30, 0, TimeSpan.Zero))
            .Should().Be(new DateOnly(2027, 1, 11));
    }

    [Fact]
    public void StockholmDate_InSummer_UsesUtcPlusTwo()
    {
        // 22:30 UTC on 1 Jul is 00:30 on 2 Jul in Stockholm (CEST).
        DailyChallengeCalendar.StockholmDate(new DateTimeOffset(2027, 7, 1, 22, 30, 0, TimeSpan.Zero))
            .Should().Be(new DateOnly(2027, 7, 2));
        DailyChallengeCalendar.StockholmDate(new DateTimeOffset(2027, 7, 1, 21, 30, 0, TimeSpan.Zero))
            .Should().Be(new DateOnly(2027, 7, 1));
    }

    [Fact]
    public void StockholmOffset_SwitchesOnLastSundayOfOctober()
    {
        // DST ends 01:00 UTC on Sunday 25 Oct 2026.
        DailyChallengeCalendar.StockholmOffset(new DateTime(2026, 10, 25, 0, 59, 0, DateTimeKind.Utc)).Should().Be(TimeSpan.FromHours(2));
        DailyChallengeCalendar.StockholmOffset(new DateTime(2026, 10, 25, 1, 0, 0, DateTimeKind.Utc)).Should().Be(TimeSpan.FromHours(1));
    }

    [Fact]
    public void NextChallengeStartsAt_IsNextStockholmMidnightInUtc()
    {
        DailyChallengeCalendar.NextChallengeStartsAt(new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero))
            .Should().Be(new DateTimeOffset(2027, 1, 10, 23, 0, 0, TimeSpan.Zero));
        DailyChallengeCalendar.NextChallengeStartsAt(new DateTimeOffset(2027, 7, 1, 12, 0, 0, TimeSpan.Zero))
            .Should().Be(new DateTimeOffset(2027, 7, 1, 22, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void NumberFor_StartsAtOneOnEpoch() =>
        DailyChallengeCalendar.NumberFor(DailyChallengeCalendar.Epoch.AddDays(141)).Should().Be(142);

    [Fact]
    public void Streaks_CountConsecutiveDays()
    {
        var today = new DateOnly(2026, 11, 10);
        var dates = new[] { today.AddDays(-1), today.AddDays(-2), today.AddDays(-4), today.AddDays(-5), today.AddDays(-6) };

        DailyStreaks.Current(dates, today).Should().Be(2);
        DailyStreaks.Longest(dates).Should().Be(3);
        DailyStreaks.Current([today.AddDays(-3)], today).Should().Be(0);
    }
}
