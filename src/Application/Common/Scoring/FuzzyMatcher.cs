using System.Text.RegularExpressions;

namespace Application.Common.Scoring;

/// <summary>
/// Server-side port of the frontend's <c>src/lib/utils/fuzzy-match.ts</c>. The two must stay in
/// sync: the play/results pages show the player a score computed in the browser, and the server
/// recomputes the same score for leaderboards and the daily challenge.
/// </summary>
public static partial class FuzzyMatcher
{
    /// <summary>Minimum similarity (0-100) for a fuzzy match, same as the frontend.</summary>
    public const int SimilarityThreshold = 80;

    /// <summary>
    /// Fuzzy match used for artist names (and song titles in quick play / daily challenge):
    /// normalized exact match, or at least 80% Levenshtein similarity after normalization.
    /// </summary>
    public static bool IsArtistMatch(string? userAnswer, string? correctAnswer)
    {
        if (string.IsNullOrEmpty(userAnswer) || string.IsNullOrEmpty(correctAnswer))
        {
            return false;
        }

        var normalizedUser = NormalizeName(userAnswer);
        var normalizedCorrect = NormalizeName(correctAnswer);

        if (normalizedUser == normalizedCorrect)
        {
            return true;
        }

        return SimilarityPercentage(normalizedUser, normalizedCorrect) >= SimilarityThreshold;
    }

    /// <summary>Case-insensitive, trimmed exact comparison used for quiz question answers.</summary>
    public static bool IsExactMatch(string? userAnswer, string? correctAnswer)
    {
        if (string.IsNullOrEmpty(userAnswer) || string.IsNullOrEmpty(correctAnswer))
        {
            return false;
        }

#pragma warning disable CA1308 // Lowercase on purpose: must match the frontend's toLowerCase() exactly
        return string.Equals(
            userAnswer.Trim().ToLowerInvariant(),
            correctAnswer.Trim().ToLowerInvariant(),
            StringComparison.Ordinal);
#pragma warning restore CA1308
    }

    /// <summary>
    /// Lowercase, drop a leading "the ", strip common punctuation, collapse whitespace, trim.
    /// Mirrors <c>normalizeArtistName</c> in the frontend, step for step.
    /// </summary>
    internal static string NormalizeName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

#pragma warning disable CA1308 // Lowercase on purpose: must match the frontend's toLowerCase() exactly
        var value = name.ToLowerInvariant();
#pragma warning restore CA1308
        value = LeadingTheRegex().Replace(value, string.Empty);
        value = PunctuationRegex().Replace(value, string.Empty);
        value = WhitespaceRegex().Replace(value, " ");
        return value.Trim();
    }

    internal static int SimilarityPercentage(string a, string b)
    {
        if (a == b)
        {
            return 100;
        }

        if (a.Length == 0 || b.Length == 0)
        {
            return 0;
        }

        var distance = LevenshteinDistance(a, b);
        var maxLength = Math.Max(a.Length, b.Length);
        // JS Math.round rounds .5 up; values here are non-negative so AwayFromZero matches.
        return (int)Math.Round((maxLength - distance) / (double)maxLength * 100, MidpointRounding.AwayFromZero);
    }

    internal static int LevenshteinDistance(string a, string b)
    {
        var previous = new int[a.Length + 1];
        var current = new int[a.Length + 1];

        for (var j = 0; j <= a.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= b.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= a.Length; j++)
            {
                current[j] = b[i - 1] == a[j - 1]
                    ? previous[j - 1]
                    : Math.Min(previous[j - 1] + 1, Math.Min(current[j - 1] + 1, previous[j] + 1));
            }

            (previous, current) = (current, previous);
        }

        return previous[a.Length];
    }

    [GeneratedRegex(@"^the\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingTheRegex();

    [GeneratedRegex(@"[/\-'.&,!?()\[\]{}]", RegexOptions.CultureInvariant)]
    private static partial Regex PunctuationRegex();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex WhitespaceRegex();
}
