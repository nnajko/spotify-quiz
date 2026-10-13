namespace Domain.Enums;

/// <summary>
/// What an automated quiz review actually did to the quiz.
/// </summary>
public enum ModerationAction
{
    /// <summary>
    /// Nothing was changed (shadow mode, or the decision was left to an admin).
    /// </summary>
    None = 0,

    /// <summary>
    /// The quiz was approved and published automatically.
    /// </summary>
    AutoApproved = 1,

    /// <summary>
    /// The quiz was sent back to draft with feedback for the owner.
    /// </summary>
    ChangesRequested = 2,

    /// <summary>
    /// The quiz stays in the admin queue.
    /// </summary>
    LeftForHuman = 3,

    /// <summary>
    /// The quiz changed or left the approval queue while it was being reviewed, so the result was not applied.
    /// </summary>
    Stale = 4
}
