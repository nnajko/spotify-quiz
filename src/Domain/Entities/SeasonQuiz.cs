using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// A curated quiz on a seasonal page (e.g. /julquiz), in admin-defined order. Only approved
/// quizzes are shown publicly, so a quiz can be added while it waits for review.
/// </summary>
public class SeasonQuiz : BaseEntity
{
    /// <summary>Slug from <see cref="SeasonCatalog"/>.</summary>
    public required string SeasonSlug { get; init; }

    public required Guid QuizId { get; init; }

    public Quiz? Quiz { get; init; }

    /// <summary>Position on the season page, lowest first.</summary>
    public int SortOrder { get; set; }

    public DateTimeOffset AddedOnUtc { get; init; }
}
