namespace Application.Common.DTOs;

/// <summary>State of a quiz's favorite/bookmark from the perspective of the current user.</summary>
public sealed record QuizFavoriteDto
{
    /// <summary>Total number of users who have favorited this quiz (public count).</summary>
    public required int Count { get; init; }

    /// <summary>True if the current user has favorited this quiz. False when not favorited or anonymous.</summary>
    public required bool Favorited { get; init; }
}
