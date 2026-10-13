namespace Application.Features.DailyChallenges;

/// <summary>
/// Calendar math for the daily challenge. Days follow Swedish time (Europe/Stockholm), using the
/// EU daylight-saving rule directly rather than the OS time zone database, so the result is the
/// same on every host (the Alpine container image ships without tzdata).
/// </summary>
public static class DailyChallengeCalendar
{
    /// <summary>The date of challenge #1.</summary>
    public static readonly DateOnly Epoch = new(2026, 10, 13);

    /// <summary>How long a song is kept out of the automatic selection after being used.</summary>
    public const int RepeatWindowDays = 60;

    /// <summary>The Stockholm calendar date at the given instant.</summary>
    public static DateOnly StockholmDate(DateTimeOffset instant)
    {
        var utc = instant.UtcDateTime;
        return DateOnly.FromDateTime(utc + StockholmOffset(utc));
    }

    /// <summary>The UTC instant when the next Stockholm day (and challenge) starts.</summary>
    public static DateTimeOffset NextChallengeStartsAt(DateTimeOffset instant)
    {
        var tomorrow = StockholmDate(instant).AddDays(1);
        var localMidnight = tomorrow.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        // Midnight is never inside a DST transition in Sweden (they happen at 02:00/03:00 local),
        // so the offset at midnight minus one hour of slack is unambiguous.
        var offset = StockholmOffset(DateTime.SpecifyKind(localMidnight.AddHours(-2), DateTimeKind.Utc));
        return new DateTimeOffset(localMidnight, offset).ToUniversalTime();
    }

    /// <summary>Sequential challenge number for a date (#1 on <see cref="Epoch"/>).</summary>
    public static int NumberFor(DateOnly date) => date.DayNumber - Epoch.DayNumber + 1;

    /// <summary>
    /// UTC offset of Swedish time at a UTC instant: CEST (+2) from 01:00 UTC on the last Sunday of
    /// March until 01:00 UTC on the last Sunday of October, otherwise CET (+1).
    /// </summary>
    internal static TimeSpan StockholmOffset(DateTime utc)
    {
        var dstStart = LastSundayAtOneUtc(utc.Year, 3);
        var dstEnd = LastSundayAtOneUtc(utc.Year, 10);
        return utc >= dstStart && utc < dstEnd ? TimeSpan.FromHours(2) : TimeSpan.FromHours(1);
    }

    private static DateTime LastSundayAtOneUtc(int year, int month)
    {
        var last = new DateTime(year, month, DateTime.DaysInMonth(year, month), 1, 0, 0, DateTimeKind.Utc);
        return last.AddDays(-(int)last.DayOfWeek);
    }
}
