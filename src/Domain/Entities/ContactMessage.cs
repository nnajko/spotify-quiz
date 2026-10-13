using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// Represents a contact form submission stored in the database.
/// </summary>
public class ContactMessage : BaseAuditableEntity
{
    /// <summary>
    /// The email address of the person who submitted the contact form.
    /// </summary>
    public required string Email { get; init; }

    /// <summary>
    /// The message content.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// The IP address of the client (for reference/spam detection). Cleared by the
    /// data-retention job after a short period.
    /// </summary>
    public string? ClientIp { get; set; }

    /// <summary>
    /// Whether the message has been read by an admin.
    /// </summary>
    public bool IsRead { get; set; }

    /// <summary>
    /// When the message was marked as read.
    /// </summary>
    public DateTimeOffset? ReadAt { get; set; }
}