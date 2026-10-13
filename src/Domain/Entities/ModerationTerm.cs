using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

/// <summary>
/// An admin-managed word-list entry that extends or overrides the built-in moderation word lists.
/// </summary>
public class ModerationTerm : BaseAuditableEntity
{
    /// <summary>
    /// The term as entered by the admin. Matching normalizes it the same way as quiz text.
    /// </summary>
    public required string Term { get; init; }

    public ModerationTermKind Kind { get; init; }

    /// <summary>
    /// Optional admin note, e.g. why a term is allowed.
    /// </summary>
    public string? Note { get; init; }
}
