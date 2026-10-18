namespace Application.Common.Interfaces;

/// <summary>Pacing, links and sender details for admin mailings ("Utskick").</summary>
public interface IMailingSettings
{
    /// <summary>Emails sent per minute while a mailing is sending.</summary>
    int PerMinute { get; }

    /// <summary>Mailing emails sent in any rolling 24 hours, across all mailings.</summary>
    int DailyLimit { get; }

    /// <summary>The site, for links in the email (Spela, Skapa, unsubscribe page).</summary>
    Uri FrontendBaseUrl { get; }

    /// <summary>This API's public URL, for the one-click List-Unsubscribe header (optional).</summary>
    Uri? ApiBaseUrl { get; }

    /// <summary>Sender name shown in the footer (e.g. "Niklas Blomqvist / Quizlas").</summary>
    string BusinessName { get; }

    /// <summary>Contact address shown in the footer and used for mailto unsubscribe.</summary>
    string ContactEmail { get; }
}

/// <summary>
/// Signed, non-expiring unsubscribe tokens for news emails. The token identifies the user, so
/// the link works without signing in; it can't be forged without the server secret.
/// </summary>
public interface IMailingUnsubscribeTokens
{
    string Create(Guid userId);

    /// <summary>The user id, or null for a missing, malformed or forged token.</summary>
    Guid? Validate(string? token);
}
