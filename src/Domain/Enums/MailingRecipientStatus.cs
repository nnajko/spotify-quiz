namespace Domain.Enums;

/// <summary>Delivery state of one mailing recipient.</summary>
public enum MailingRecipientStatus
{
    /// <summary>Waiting to be sent.</summary>
    Pending = 0,

    /// <summary>The email was handed to the mail server.</summary>
    Sent = 1,

    /// <summary>Sending failed (or was interrupted); can be retried by an admin.</summary>
    Failed = 2,

    /// <summary>Not sent: opted out, unverified, deleted, or the mailing was cancelled.</summary>
    Skipped = 3
}
