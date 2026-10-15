namespace Application.Features.Seasons;

/// <summary>A season in the admin overview.</summary>
public sealed record AdminSeasonDto
{
    public required string Slug { get; init; }
    public required string Name { get; init; }

    /// <summary>All curated quizzes, including ones waiting for review.</summary>
    public required int QuizCount { get; init; }

    /// <summary>Curated quizzes that are published, i.e. shown on the page.</summary>
    public required int PublishedCount { get; init; }
}

/// <summary>A curated quiz in a season's list, as the admin sees it.</summary>
public sealed record AdminSeasonQuizDto
{
    public required Guid QuizId { get; init; }
    public required string Title { get; init; }
    public required string PublicationStatus { get; init; }
    public string? OwnerDisplayName { get; init; }
    public string? CoverImageThumbUrl { get; init; }
    public required int SongCount { get; init; }
    public required int SortOrder { get; init; }
    public required DateTimeOffset AddedOnUtc { get; init; }
}
