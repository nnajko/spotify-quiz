using Application.Common.DTOs;

using SharedKernel;

namespace Application.Common.Interfaces;

/// <summary>
/// Service for sending emails via SMTP.
/// All user-facing email methods accept a language parameter for localization.
/// </summary>
public interface IEmailService
{
    /// <summary>
    /// Sends a contact form submission email to the admin.
    /// </summary>
    /// <param name="senderEmail">The email address of the person submitting the contact form.</param>
    /// <param name="message">The message content.</param>
    /// <param name="clientIp">The IP address of the client for rate limiting.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Success result or failure with error.</returns>
    Task<Result> SendContactEmailAsync(
        string senderEmail,
        string message,
        string? clientIp,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a welcome email to a newly registered user.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="firstName">The user's first name.</param>
    /// <param name="language">The user's preferred language (e.g., "en", "sv").</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Success result or failure with error.</returns>
    Task<Result> SendWelcomeEmailAsync(
        string email,
        string firstName,
        string language = "sv",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a password reset email with a reset link.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="resetToken">The password reset token.</param>
    /// <param name="language">The user's preferred language (e.g., "en", "sv").</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Success result or failure with error.</returns>
    Task<Result> SendPasswordResetEmailAsync(
        string email,
        string resetToken,
        string language = "sv",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a confirmation that the user's password was successfully reset.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="language">The user's preferred language (e.g., "en", "sv").</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Success result or failure with error.</returns>
    Task<Result> SendPasswordResetConfirmationEmailAsync(
        string email,
        string language = "sv",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends an email verification link to a newly registered user.
    /// </summary>
    /// <param name="email">The user's email address.</param>
    /// <param name="firstName">The user's first name.</param>
    /// <param name="verificationToken">The raw verification token.</param>
    /// <param name="language">The user's preferred language (e.g., "en", "sv").</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Success result or failure with error.</returns>
    Task<Result> SendEmailVerificationAsync(
        string email,
        string firstName,
        string verificationToken,
        string language = "sv",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Notifies the admin (via the configured ToEmail) that a new user just verified
    /// their email and is now an active user. Fired from <c>VerifyEmailCommand</c>, not
    /// from registration, so spam-bot signups that never verify don't generate noise.
    /// </summary>
    Task<Result> SendAdminNewUserNotificationAsync(
        string email,
        string firstName,
        string lastName,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends the one-off apology email to a user whose original verification email never
    /// arrived, with a fresh verification link and a note about the bonus credit.
    /// </summary>
    /// <param name="validityDays">How long the link is valid (shown in the email).</param>
    Task<Result> SendReengagementEmailAsync(
        string email,
        string firstName,
        string verificationToken,
        int validityDays,
        string language = "sv",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Renders the re-engagement email (subject + HTML) without sending it, for admin previews.
    /// </summary>
    EmailPreview RenderReengagementEmail(string firstName, string verificationToken, int validityDays, string language);

    /// <summary>
    /// Sends the order confirmation for a credit purchase, including the buyer's waiver of the
    /// right of withdrawal and the seller's identity.
    /// </summary>
    Task<Result> SendOrderConfirmationEmailAsync(
        OrderConfirmationEmailDto order,
        string language = "sv",
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells a user that the quiz they started generating is ready, with a link to its
    /// "what next?" page.
    /// </summary>
    Task<Result> SendQuizReadyEmailAsync(
        string email,
        string firstName,
        Guid quizId,
        string quizTitle,
        string language = "sv",
        CancellationToken cancellationToken = default);

    /// <summary>Renders the quiz-ready email (subject + HTML) without sending it.</summary>
    EmailPreview RenderQuizReadyEmail(string firstName, Guid quizId, string quizTitle, string language);

    /// <summary>
    /// Wraps an admin mailing (already rendered to safe HTML) in the shared email layout.
    /// </summary>
    EmailPreview RenderMailingEmail(MailingEmailContent content);

    /// <summary>
    /// Sends a rendered mailing with List-Unsubscribe headers (RFC 2369 / RFC 8058 one-click).
    /// </summary>
    Task<Result> SendMailingEmailAsync(
        string email,
        EmailPreview mailing,
        MailingUnsubscribe unsubscribe,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Parts of an admin mailing. <see cref="Heading"/> and <see cref="Preheader"/> are plain text
/// (encoded by the layout); <see cref="BodyHtml"/> and <see cref="FooterHtml"/> are trusted HTML
/// produced by the mailing renderer.
/// </summary>
public sealed record MailingEmailContent(string Subject, string Preheader, string Heading, string BodyHtml, string FooterHtml);

/// <summary>
/// Unsubscribe targets for the List-Unsubscribe header: an https URL that accepts a one-click
/// POST (optional) and a mailto fallback (optional).
/// </summary>
public sealed record MailingUnsubscribe(Uri? OneClickUrl, string? Mailto);

/// <summary>
/// A rendered email, used for previews in the admin panel.
/// </summary>
public sealed record EmailPreview(string Subject, string Html);