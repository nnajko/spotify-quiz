using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

/// <summary>
/// One recipient of a mailing. Unique per (mailing, user), so nobody is emailed or credited
/// twice for the same mailing.
/// </summary>
public class MailingRecipient : BaseEntity
{
    public const int MaxErrorLength = 500;

    public required Guid MailingId { get; init; }

    public Mailing? Mailing { get; init; }

    public required Guid UserId { get; init; }

    public User? User { get; init; }

    /// <summary>The address at the time sending started.</summary>
    public required string Email { get; init; }

    public MailingRecipientStatus Status { get; set; } = MailingRecipientStatus.Pending;

    public int Attempts { get; set; }

    /// <summary>
    /// Set just before the email is handed to the mail server and cleared afterwards. A
    /// recipient left with this set (a crash mid-send) is marked failed instead of being
    /// resent automatically, because it may already have been delivered.
    /// </summary>
    public DateTimeOffset? AttemptStartedOnUtc { get; set; }

    public DateTimeOffset? SentOnUtc { get; set; }

    public DateTimeOffset? BonusGrantedOnUtc { get; set; }

    /// <summary>Last error, or why the recipient was skipped.</summary>
    public string? Error { get; set; }
}
