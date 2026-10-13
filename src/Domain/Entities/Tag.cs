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

    /// <summary>
    /// If true (and active), the tag is also a featured themed collection with its own public,
    /// server-rendered landing page at /explore/{Slug}.
    /// </summary>
    public bool IsCollection { get; set; }

    public string? CollectionTitleSv { get; set; }
    public string? CollectionTitleEn { get; set; }

    /// <summary>Intro / SEO copy shown at the top of the collection page.</summary>
    public string? CollectionIntroSv { get; set; }
    public string? CollectionIntroEn { get; set; }

    /// <summary>Ascending display order of collections on /explore.</summary>
    public int CollectionSortOrder { get; set; }

    public Collection<Quiz> Quizzes { get; init; } = [];
}
