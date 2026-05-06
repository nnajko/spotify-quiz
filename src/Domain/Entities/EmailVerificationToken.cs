using Domain.Common;

namespace Domain.Entities;

public class EmailVerificationToken : BaseEntity
{
    /// <summary>
    /// The ID of the user this verification token belongs to.
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// The hashed verification token value.
    /// </summary>
    public required string TokenHash { get; init; }

    /// <summary>
    /// When this token expires.
    /// </summary>
    public required DateTimeOffset ExpiresOnUtc { get; init; }

    /// <summary>
    /// When this token was used (null if not yet used).
    /// </summary>
    public DateTimeOffset? UsedOnUtc { get; set; }

    /// <summary>
    /// When this token was created.
    /// </summary>
    public DateTimeOffset CreatedOnUtc { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Navigation property to the user.
    /// </summary>
    public User? User { get; init; }

    /// <summary>
    /// Whether this token has been used.
    /// </summary>
    public bool IsUsed => UsedOnUtc.HasValue;

    /// <summary>
    /// Whether this token has expired.
    /// </summary>
    public bool IsExpired => ExpiresOnUtc < DateTimeOffset.UtcNow;

    /// <summary>
    /// Whether this token is valid (not used and not expired).
    /// </summary>
    public bool IsValid => !IsUsed && !IsExpired;
}