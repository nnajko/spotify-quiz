using System.Collections.ObjectModel;

using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// Admin-curated taxonomy label that creators can assign to their quizzes for discovery on /explore.
/// </summary>
public class Tag : BaseAuditableEntity
{
    /// <summary>URL-safe lowercase slug, e.g. "80s-rock". Unique.</summary>
    public required string Slug { get; set; }

    /// <summary>Display label, e.g. "80s Rock".</summary>
    public required string Name { get; set; }

    /// <summary>If false, the tag is hidden from creators and from the public /explore filter.</summary>
    public bool IsActive { get; set; } = true;

    public Collection<Quiz> Quizzes { get; init; } = [];
}
