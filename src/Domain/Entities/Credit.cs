using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// Represents a single credit that can be used to generate quizzes.
/// Credits expire after a set period (default 2 years).
/// </summary>
public class Credit : BaseAuditableEntity
{
    /// <summary>
    /// The user who owns this credit.
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Navigation property to the user.
    /// </summary>
    public User? User { get; init; }

    /// <summary>
    /// When this credit expires and can no longer be used.
    /// </summary>
    public required DateTimeOffset ExpiresAt { get; init; }

    /// <summary>
    /// Whether this credit has been used.
    /// </summary>
    public bool IsUsed { get; set; }

    /// <summary>
    /// When this credit was used (if used).
    /// </summary>
    public DateTimeOffset? UsedAt { get; set; }

    /// <summary>
    /// The quiz that was generated using this credit (if used).
    /// </summary>
    public Guid? UsedForQuizId { get; set; }

    /// <summary>
    /// Source of this credit (e.g., "registration_bonus", "purchase", "admin_grant", "refund").
    /// </summary>
    public required string Source { get; init; }

    /// <summary>
    /// Optional reference to external transaction (e.g., Stripe payment ID).
    /// </summary>
    public string? ExternalReference { get; init; }

    /// <summary>
    /// Checks if this credit is valid (not used and not expired).
    /// </summary>
    public bool IsValid => !IsUsed && ExpiresAt > DateTimeOffset.UtcNow;

    /// <summary>
    /// Default expiration period for credits (2 years).
    /// </summary>
    public static readonly TimeSpan DefaultExpirationPeriod = TimeSpan.FromDays(365 * 2);
}
