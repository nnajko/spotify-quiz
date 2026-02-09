using SharedKernel;

namespace Application.Common.Interfaces;

/// <summary>
/// Service for sending emails.
/// </summary>
public interface IEmailService
{
    /// <summary>
    /// Sends a contact form submission email.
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
}
