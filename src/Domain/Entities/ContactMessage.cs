using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

/// <summary>
/// Represents a contact form submission stored in the database.
/// </summary>
public class ContactMessage : BaseAuditableEntity
{
    /// <summary>Highest feedback rating (😍); 1 is the lowest (🙁).</summary>
    public const int MaxRating = 4;

    /// <summary>Longest stored page path for feedback.</summary>
    public const int MaxPagePathLength = 200;

    /// <summary>
    /// The email address of the person who submitted the contact form. Empty for anonymous
    /// feedback.
    /// </summary>
    public required string Email { get; init; }

    /// <summary>Contact form or feedback.</summary>
    public ContactMessageKind Kind { get; init; }

    /// <summary>Feedback only: 1 (🙁) to 4 (😍), or null when not given.</summary>
    public int? Rating { get; init; }

    /// <summary>Feedback only: the page it was sent from (path only, no query string).</summary>
    public string? PagePath { get; init; }

    /// <summary>Feedback only: "mobile" or "desktop".</summary>
    public string? DeviceKind { get; init; }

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