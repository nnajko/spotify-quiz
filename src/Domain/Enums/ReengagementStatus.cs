namespace Domain.Enums;

/// <summary>
/// Delivery state of a re-engagement email to an unverified user.
/// </summary>
public enum ReengagementStatus
{
    /// <summary>
    /// Waiting to be sent (also covers failed attempts that will be retried).
    /// </summary>
    Queued = 0,

    /// <summary>
    /// The email was sent successfully.
    /// </summary>
    Sent = 1,

    /// <summary>
    /// Sending failed on every allowed attempt.
    /// </summary>
    Failed = 2,

    /// <summary>
    /// Not sent because it was no longer needed (e.g. the user verified in the meantime).
    /// </summary>
    Skipped = 3
}
