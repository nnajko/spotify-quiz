using SharedKernel;

namespace Application.Common.Interfaces;

/// <summary>
/// Service for sending emails via Amazon SES.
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
}