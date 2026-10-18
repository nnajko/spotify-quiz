namespace Domain.Enums;

/// <summary>Who a mailing (admin "Utskick") is sent to.</summary>
public enum MailingAudience
{
    /// <summary>Every user with a verified email who hasn't opted out of news.</summary>
    AllVerified = 0,

    /// <summary>Verified users with at least one completed Stripe purchase.</summary>
    Paying = 1,

    /// <summary>Only the admin who starts the mailing (a dry run through the real pipeline).</summary>
    TestOnly = 2
}
