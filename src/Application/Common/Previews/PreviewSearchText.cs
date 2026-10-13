using System.Text.RegularExpressions;

using Application.Common.Scoring;

namespace Application.Common.Previews;

/// <summary>
/// Cleans Spotify-style track metadata before a text search for a preview clip, and decides
/// whether a search result really is the same song. Spotify titles often carry suffixes such as
/// " - Remastered 2011" or "(feat. X)" that make iTunes/Deezer text searches miss, and Spotify
/// joins several artists with ", ". Accepting the wrong song's preview is worse than having
/// none, so search results are only used when artist and title both match.
/// </summary>
public static partial class PreviewSearchText
{
    // Words that mark a bracketed part or a " - …" suffix as version info rather than part of the title.
    private const string VersionWords =
        @"remaster(?:ed)?|feat\.?|ft\.?|featuring|with|live|radio edit|single version|album version|" +
        @"mono|stereo|edit|version|mix|remix|from|bonus track|acoustic|demo|instrumental";

    /// <summary>
    /// Removes version info such as " - Remastered 2011", "(2009 Remaster)", "(feat. X)",
    /// "[feat. X]", " - Radio Edit", " - Live", " - From "Film"" and " - Original Mix".
    /// Titles that consist only of such info are returned unchanged.
    /// </summary>
    public static string CleanTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return string.Empty;
        }

        var cleaned = BracketedVersionRegex().Replace(title, string.Empty);
        cleaned = DashVersionSuffixRegex().Replace(cleaned, string.Empty);
        cleaned = WhitespaceRegex().Replace(cleaned, " ").Trim();

        return cleaned.Length == 0 ? title.Trim() : cleaned;
    }

    /// <summary>
    /// The first artist only: Spotify lists several artists as "A, B", and a "feat." part may be
    /// included in the artist field ("Avicii, Aloe Blacc" → "Avicii").
    /// </summary>
    public static string PrimaryArtist(string? artist)
    {
        if (string.IsNullOrWhiteSpace(artist))
        {
            return string.Empty;
        }

        var first = artist.Split(',', 2)[0];
        first = FeaturingInArtistRegex().Replace(first, string.Empty);
        return WhitespaceRegex().Replace(first, " ").Trim();
    }

    /// <summary>
    /// True when a search result is the same song as the query: the primary artists match (or
    /// one contains the other, for duo/group credits) and the cleaned titles match. Comparison
    /// is case-insensitive and tolerant of small spelling differences.
    /// </summary>
    public static bool IsSameSong(string queryArtist, string queryTitle, string? resultArtist, string? resultTitle)
    {
        if (string.IsNullOrWhiteSpace(resultArtist) || string.IsNullOrWhiteSpace(resultTitle))
        {
            return false;
        }

        return ArtistMatches(PrimaryArtist(queryArtist), resultArtist)
            && TitleMatches(CleanTitle(queryTitle), CleanTitle(resultTitle));
    }

    private static bool ArtistMatches(string queryArtist, string resultArtist)
    {
        var query = Normalize(queryArtist);
        var result = Normalize(resultArtist);
        var resultPrimary = Normalize(PrimaryArtist(resultArtist));
        if (query.Length == 0)
        {
            return false;
        }

        // "Avicii" vs "Avicii & Aloe Blacc": a whole-word containment counts as the same artist.
        return FuzzyMatcher.IsArtistMatch(query, resultPrimary)
            || FuzzyMatcher.IsArtistMatch(query, result)
            || ContainsWords(result, query)
            || ContainsWords(query, resultPrimary);
    }

    private static bool TitleMatches(string queryTitle, string resultTitle)
    {
        var query = Normalize(queryTitle);
        var result = Normalize(resultTitle);
        return query.Length > 0 && FuzzyMatcher.IsArtistMatch(query, result);
    }

    /// <summary>Fuzzy-matcher normalization plus removal of quotes, which catalogues use inconsistently ('"Heroes"').</summary>
    private static string Normalize(string value) =>
        FuzzyMatcher.NormalizeName(QuotesRegex().Replace(value, string.Empty));

    private static bool ContainsWords(string haystack, string needle) =>
        needle.Length >= 3 && $" {haystack} ".Contains($" {needle} ", StringComparison.Ordinal);

    [GeneratedRegex(@"\s*[\(\[][^\)\]]*\b(?:" + VersionWords + @")\b[^\)\]]*[\)\]]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BracketedVersionRegex();

    [GeneratedRegex(@"\s+[-–—]\s+[^-–—]*\b(?:" + VersionWords + @"|original)\b.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DashVersionSuffixRegex();

    [GeneratedRegex(@"\s+(?:feat\.?|ft\.?|featuring)\s+.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FeaturingInArtistRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex("[\"'“”‘’«»`´]")]
    private static partial Regex QuotesRegex();
}
