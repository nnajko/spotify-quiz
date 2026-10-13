namespace Application.Features.DailyChallenges;

/// <summary>Streak = consecutive days with a completed challenge.</summary>
internal static class DailyStreaks
{
    /// <summary>
    /// The streak still alive today: it ends today, or yesterday if today isn't played yet.
    /// </summary>
    public static int Current(IEnumerable<DateOnly> completedDates, DateOnly today)
    {
        var days = completedDates.ToHashSet();
        var cursor = days.Contains(today) ? today : today.AddDays(-1);
        var streak = 0;
        while (days.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return streak;
    }

    public static int Longest(IEnumerable<DateOnly> completedDates)
    {
        var longest = 0;
        var run = 0;
        DateOnly? previous = null;
        foreach (var date in completedDates.Distinct().Order())
        {
            run = previous is { } p && p.AddDays(1) == date ? run + 1 : 1;
            longest = Math.Max(longest, run);
            previous = date;
        }

        return longest;
    }
}
