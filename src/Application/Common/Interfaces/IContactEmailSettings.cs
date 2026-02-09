namespace Application.Common.Interfaces;

/// <summary>
/// Settings for contact form email notifications.
/// </summary>
public interface IContactEmailSettings
{
    /// <summary>
    /// Whether to send email notifications for contact form submissions.
    /// </summary>
    bool SendEmailNotifications { get; }
}
