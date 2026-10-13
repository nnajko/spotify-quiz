namespace Domain.Enums;

/// <summary>
/// Handling state of a quiz report.
/// </summary>
public enum QuizReportStatus
{
    /// <summary>
    /// Not yet handled.
    /// </summary>
    Open = 0,

    /// <summary>
    /// The problem was fixed (by the owner or an admin).
    /// </summary>
    Resolved = 1,

    /// <summary>
    /// Reviewed and judged not to need a change.
    /// </summary>
    Dismissed = 2
}
