namespace Domain.Enums;

/// <summary>
/// Whether an admin-managed moderation term is blocked or explicitly allowed.
/// </summary>
public enum ModerationTermKind
{
    /// <summary>
    /// The term is flagged when found in quiz text.
    /// </summary>
    Deny = 0,

    /// <summary>
    /// The term is never flagged, e.g. an artist name or song title that only looks offensive.
    /// </summary>
    Allow = 1
}
