namespace Domain.Enums;

/// <summary>
/// How automated quiz moderation is applied.
/// </summary>
public enum ModerationMode
{
    /// <summary>
    /// No automated review. Admins approve every quiz manually.
    /// </summary>
    Off = 0,

    /// <summary>
    /// Automated review runs and is recorded, but never changes a quiz's status.
    /// </summary>
    Shadow = 1,

    /// <summary>
    /// Automated review approves clear-cut quizzes and sends obvious problems back to the owner.
    /// Everything uncertain stays in the admin queue.
    /// </summary>
    Auto = 2
}
