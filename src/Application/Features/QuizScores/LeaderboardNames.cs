namespace Application.Features.QuizScores;

internal static class LeaderboardNames
{
    /// <summary>
    /// Public name on a leaderboard: the user's handle if they chose one, otherwise first name
    /// plus last initial ("Anna K."). Never the email address.
    /// </summary>
    public static string For(string? username, string firstName, string lastName)
    {
        if (!string.IsNullOrWhiteSpace(username))
        {
            return username;
        }

        var first = firstName.Trim();
        var last = lastName.Trim();
        return last.Length > 0 ? $"{first} {char.ToUpperInvariant(last[0])}." : first;
    }
}
