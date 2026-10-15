namespace Application.Common.Scoring;

/// <summary>
/// Rules for the "Gissa året" step. A song only gets a year step when its original release year
/// has been checked (see <c>UpdateSongsJob</c>): Spotify's album year is often a remaster or a
/// compilation, which would make the "correct" answer wrong.
/// </summary>
public static class YearGuessScoring
{
    /// <summary>Earliest year a player can pick and a song year can count as plausible.</summary>
    public const int MinYear = 1900;

    /// <summary>Points for an exact guess, within 2 years and within 5 years, on a 1-point-per-part scale.</summary>
    public const int ExactPoints = 3;
    public const int ClosePoints = 2;
    public const int NearPoints = 1;

    public const int CloseRange = 2;
    public const int NearRange = 5;

    /// <summary>The year to ask about, or null when the song shouldn't get a year step.</summary>
    public static int? EligibleYear(int year, bool originalReleaseVerified, int currentYear) =>
        originalReleaseVerified && year >= MinYear && year <= currentYear ? year : null;

    /// <summary>3 for the exact year, 2 within ±2 years, 1 within ±5 years, otherwise 0.</summary>
    public static int Points(int? guess, int? correctYear)
    {
        if (guess is not { } g || correctYear is not { } year)
        {
            return 0;
        }

        var diff = Math.Abs(g - year);
        return diff switch
        {
            0 => ExactPoints,
            <= CloseRange => ClosePoints,
            <= NearRange => NearPoints,
            _ => 0
        };
    }

    /// <summary>Guesses outside the slider's range are treated as no guess.</summary>
    public static int? Normalize(int? guess, int currentYear) =>
        guess is { } g && g >= MinYear && g <= currentYear + 1 ? g : null;
}
