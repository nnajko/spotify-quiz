namespace SharedKernel;

/// <summary>
/// Song-count limits for quiz generation. The free tier (users who have never paid)
/// is capped lower than the paid tier to encourage purchases.
/// </summary>
public static class QuizSongLimits
{
    public const int Min = 2;
    public const int FreeTierMax = 10;
    public const int PaidTierMax = 25;
}
