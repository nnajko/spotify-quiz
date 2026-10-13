namespace Domain.Enums;

/// <summary>
/// The outcome of an automated quiz review.
/// </summary>
public enum ModerationDecision
{
    /// <summary>
    /// The quiz needs a human decision.
    /// </summary>
    NeedsHuman = 0,

    /// <summary>
    /// The quiz looks fine to publish.
    /// </summary>
    Approve = 1,

    /// <summary>
    /// The quiz has problems the owner should fix before it can be published.
    /// </summary>
    RequestChanges = 2
}
