using FluentValidation;

namespace Infrastructure.Options;

/// <summary>
/// Pacing for admin mailings ("Utskick"). Brevo's free plan allows 300 emails a day across
/// everything (including password resets and verification emails), so the default leaves room
/// for those.
/// </summary>
public sealed class MailingOptions
{
    public const string SectionName = "Mailings";

    /// <summary>Emails sent per minute while a mailing is sending.</summary>
    public int PerMinute { get; init; } = 30;

    /// <summary>Mailing emails sent in any rolling 24 hours, across all mailings.</summary>
    public int DailyLimit { get; init; } = 280;

    /// <summary>
    /// Public base URL of this API (e.g. https://api.quizlas.se). Enables the one-click
    /// List-Unsubscribe header, which inboxes POST to directly. Without it only the mailto
    /// fallback and the link in the email are offered.
    /// </summary>
    public string? ApiBaseUrl { get; init; }
}

internal sealed class MailingOptionsValidation : AbstractValidator<MailingOptions>
{
    public MailingOptionsValidation()
    {
        RuleFor(x => x.PerMinute).InclusiveBetween(1, 1000);
        RuleFor(x => x.DailyLimit).InclusiveBetween(1, 1_000_000);
        // Empty means "not configured" (e.g. Mailings__ApiBaseUrl= in .env)
        RuleFor(x => x.ApiBaseUrl)
            .Must(u => string.IsNullOrWhiteSpace(u) ||
                       (Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps))
            .WithMessage("Mailings:ApiBaseUrl must be empty or an absolute https URL.");
    }
}
