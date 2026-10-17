using System.Text.RegularExpressions;

namespace Application.Common.MultipleChoice;

/// <summary>
/// A rough Swedish-or-not guess for party options. Four options where only one is Swedish (or only
/// one isn't) give the answer away, so wrong options are picked from the same class as the right one.
/// </summary>
public static partial class SongLanguage
{
    // Common Swedish words that rarely appear in English titles (no "i", "en" or "min" lookalikes
    // that English shares too often: "I", "Min" in "Minute" is word-bounded anyway).
    [GeneratedRegex(
        @"\b(och|jag|du|det|ett|som|är|inte|din|vi|mig|dig|när|här|kärlek|sommar|natt|hjärta|livet|aldrig|alltid|vill|kan|ska|har|med|till|från|för|över|under|hela|allt|ingen|inget|tack|hej|älskar|snälla|varför|vem|vad|dag|år|tid|vår|hem|ut|upp|igen|nu|då|bara|mer|minns|ensam|dansa|dansar|sjunger|vinter|jul|midsommar|stad|land)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SwedishWords();

    [GeneratedRegex("[åäöÅÄÖ]")]
    private static partial Regex SwedishLetters();

    /// <summary>Title with å/ä/ö or a common Swedish word.</summary>
    public static bool IsSwedishTitle(string? title) =>
        !string.IsNullOrWhiteSpace(title) && (SwedishLetters().IsMatch(title) || SwedishWords().IsMatch(title));

    /// <summary>
    /// Swedish recording (ISRC country code SE) or an artist name with å/ä/ö. A Swedish ISRC also
    /// covers international hits recorded in Sweden; that's fine for keeping options balanced.
    /// </summary>
    public static bool IsSwedishArtist(string? artist, string? isrc) =>
        (isrc is { Length: >= 2 } && isrc.StartsWith("SE", StringComparison.OrdinalIgnoreCase))
        || (!string.IsNullOrWhiteSpace(artist) && SwedishLetters().IsMatch(artist));
}
