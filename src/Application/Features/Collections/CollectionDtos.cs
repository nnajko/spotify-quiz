namespace Application.Features.Collections;

/// <summary>
/// A featured themed collection (an active tag with collection metadata), as shown publicly.
/// </summary>
public sealed record CollectionDto
{
    public required Guid TagId { get; init; }
    public required string Slug { get; init; }
    public required string TitleSv { get; init; }
    public required string TitleEn { get; init; }
    public required string IntroSv { get; init; }
    public required string IntroEn { get; init; }
    public required int SortOrder { get; init; }

    /// <summary>Number of approved quizzes in the collection.</summary>
    public required int QuizCount { get; init; }
}

/// <summary>
/// Admin view of a tag's collection settings (returned for every tag, featured or not).
/// </summary>
public sealed record AdminCollectionDto
{
    public required Guid TagId { get; init; }
    public required string Slug { get; init; }
    public required string Name { get; init; }
    public required bool IsActive { get; init; }
    public required bool IsCollection { get; init; }
    public string? TitleSv { get; init; }
    public string? TitleEn { get; init; }
    public string? IntroSv { get; init; }
    public string? IntroEn { get; init; }
    public required int SortOrder { get; init; }
    public required int QuizCount { get; init; }
}

internal static class CollectionCacheKeys
{
    public const string Prefix = "collections_";
    public const string List = Prefix + "list";

    public static string BySlug(string slug) => $"{Prefix}slug_{slug}";
}
