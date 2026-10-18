using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class User : BaseEntity
{
    /// <summary>
    /// Stored in <see cref="PasswordHash"/> for accounts without a usable password (e.g. created
    /// through Google sign-in). It never matches any password; the user can set one through
    /// the forgot-password flow.
    /// </summary>
    public const string UnusablePasswordHash = "!";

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

    /// <summary>
    /// Approximate timestamp of the user's most recent authenticated request. Updated by
    /// <c>LastSeenMiddleware</c> with a 5-minute debounce, so it should be treated as
    /// "active within the last few minutes" rather than precise.
    /// </summary>
    public DateTimeOffset? LastSeenAt { get; set; }

    /// <summary>
    /// When the account was created. Used by the data-retention job to remove accounts that
    /// were never verified. Rows that existed before this column was added are backfilled by
    /// the migration from their earliest verification token.
    /// </summary>
    public DateTimeOffset CreatedOnUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Google account subject ("sub" claim) linked to this user, or null when the user has
    /// never signed in with Google. Unique across users.
    /// </summary>
    public string? GoogleSubject { get; set; }

    /// <summary>
    /// Whether to email the user when a quiz they generated is ready and they've left the site.
    /// On by default; changed under Inställningar.
    /// </summary>
    public bool QuizReadyEmails { get; set; } = true;

    /// <summary>
    /// Receive news and offers from Quizlas (admin mailings). Service emails (password reset,
    /// quiz ready, ...) are not affected. Turned off from Inställningar or the unsubscribe link.
    /// </summary>
    public bool NewsEmails { get; set; } = true;
}