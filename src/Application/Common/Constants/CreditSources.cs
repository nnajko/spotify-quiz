namespace Application.Common.Constants;

/// <summary>
/// Credit <c>Source</c> values that need to be recognised across layers.
/// </summary>
public static class CreditSources
{
    /// <summary>
    /// One-time apology credit sent with the re-engagement email to users whose verification
    /// email never arrived. A gift, so it does not move the user to the paid tier.
    /// </summary>
    public const string ReengagementBonus = "reengagement_bonus";

    /// <summary>
    /// Thank-you credit granted with an admin mailing ("Utskick") when the mailing has the bonus
    /// switched on. One per user and mailing (external reference <c>mailing:{id}</c>). A gift, so
    /// it does not move the user to the paid tier.
    /// </summary>
    public const string MailingBonus = "mailing_bonus";

    /// <summary>External reference of a mailing bonus credit.</summary>
    public static string MailingBonusReference(Guid mailingId) => $"mailing:{mailingId}";
}
