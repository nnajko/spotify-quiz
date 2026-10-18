using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

/// <summary>
/// An admin "Utskick": a news email written in a small, safe markup and sent in paced batches
/// to a fixed set of recipients (materialised when sending starts). The start/finish fields
/// double as the audit trail of who sent what and when.
/// </summary>
public class Mailing : BaseEntity
{
    public const int MaxNameLength = 200;
    public const int MaxSubjectLength = 200;
    public const int MaxPreheaderLength = 300;
    public const int MaxBodyLength = 20_000;

    public required string Name { get; set; }

    public required string Subject { get; set; }

    /// <summary>Preview text shown after the subject in most inboxes.</summary>
    public string Preheader { get; set; } = string.Empty;

    /// <summary>Body in the mailing markup (see MailingMarkup), with {variables}.</summary>
    public required string Body { get; set; }

    public MailingAudience Audience { get; set; } = MailingAudience.AllVerified;

    /// <summary>Grant one bonus credit to every recipient the email was sent to.</summary>
    public bool GrantBonusCredit { get; set; }

    public MailingStatus Status { get; set; } = MailingStatus.Draft;

    public required Guid CreatedByUserId { get; init; }

    public DateTimeOffset CreatedOnUtc { get; init; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedOnUtc { get; set; } = DateTimeOffset.UtcNow;

    public Guid? StartedByUserId { get; set; }

    public DateTimeOffset? StartedOnUtc { get; set; }

    public DateTimeOffset? CompletedOnUtc { get; set; }

    public DateTimeOffset? CancelledOnUtc { get; set; }

    /// <summary>Recipients when sending started (fixed; later signups aren't included).</summary>
    public int RecipientCount { get; set; }

    public ICollection<MailingRecipient> Recipients { get; init; } = [];
}
