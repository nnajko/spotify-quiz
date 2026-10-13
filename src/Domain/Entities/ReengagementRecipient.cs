using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

/// <summary>
/// A user who has been queued for the one-off "sorry, your verification email never arrived"
/// re-engagement email. One row per user (unique UserId) and rows are never deleted, so a user
/// can never be contacted or credited twice.
/// </summary>
public class ReengagementRecipient : BaseEntity
{
    public required Guid UserId { get; init; }

    public User? User { get; init; }

    public ReengagementStatus Status { get; set; } = ReengagementStatus.Queued;

    public DateTimeOffset QueuedOnUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// When the most recent send attempt started (used to pace batches).
    /// </summary>
    public DateTimeOffset? LastAttemptOnUtc { get; set; }

    public DateTimeOffset? SentOnUtc { get; set; }

    public DateTimeOffset? FailedOnUtc { get; set; }

    /// <summary>
    /// When the one-time bonus credit was granted (null if not granted).
    /// </summary>
    public DateTimeOffset? BonusCreditGrantedOnUtc { get; set; }

    public int Attempts { get; set; }

    /// <summary>
    /// Last error message, or the reason the recipient was skipped.
    /// </summary>
    public string? LastError { get; set; }
}
