using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class User : BaseEntity
{
    public required string Email { get; init; }
    public required string PasswordHash { get; set; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }

    /// <summary>
    /// Optional public-facing handle. When set, the user gets a public /u/{username} profile page.
    /// Lowercase letters, digits, hyphens; 3-30 characters.
    /// </summary>
    public string? Username { get; set; }

    /// <summary>
    /// The role of the user in the system.
    /// </summary>
    public UserRole Role { get; init; } = UserRole.User;

    /// <summary>
    /// The user's preferred language for emails and communications (e.g., "en", "sv").
    /// </summary>
    public string LanguagePreference { get; set; } = "sv";

    /// <summary>
    /// When the user's email was verified (null if not yet verified).
    /// </summary>
    public DateTimeOffset? EmailVerifiedOnUtc { get; set; }

    /// <summary>
    /// Whether the user's email has been verified.
    /// </summary>
    public bool IsEmailVerified => EmailVerifiedOnUtc.HasValue;
}