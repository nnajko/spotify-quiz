namespace Domain.Enums;

/// <summary>
/// Defines the publication status of a quiz.
/// </summary>
public enum PublicationStatus
{
    /// <summary>
    /// Quiz is private and has not been submitted for review.
    /// </summary>
    Draft = 0,

    /// <summary>
    /// Quiz has been submitted for admin review and is awaiting approval.
    /// </summary>
    PendingApproval = 1,

    /// <summary>
    /// Quiz has been approved by an admin and is publicly visible.
    /// </summary>
    Approved = 2,

    /// <summary>
    /// Quiz has been rejected by an admin. This is a final state.
    /// </summary>
    Rejected = 3
}
