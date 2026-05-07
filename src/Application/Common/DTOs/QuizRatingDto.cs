namespace Application.Common.DTOs;

/// <summary>Aggregated rating data for a quiz, plus (optionally) the current user's own rating.</summary>
public sealed record QuizRatingDto
{
    /// <summary>Average star rating across all votes. Null when fewer than the display threshold (3) votes exist.</summary>
    public required double? Average { get; init; }

    /// <summary>Total number of ratings. Always populated, even below the display threshold.</summary>
    public required int Count { get; init; }

    /// <summary>The current user's own rating (1–5), or null if they haven't rated yet / aren't logged in.</summary>
    public required int? MyStars { get; init; }
}
