using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// Types of credit transactions.
/// </summary>
public enum CreditTransactionType
{
    /// <summary>Credit granted (purchase, bonus, admin grant).</summary>
    Grant,
    
    /// <summary>Credit used to generate a quiz.</summary>
    Use,
    
    /// <summary>Credit refunded due to failed generation.</summary>
    Refund,
    
    /// <summary>Credit expired.</summary>
    Expire,
    
    /// <summary>Credit revoked by admin.</summary>
    Revoke
}

/// <summary>
/// Audit trail for all credit operations.
/// </summary>
public class CreditTransaction : BaseEntity
{
    /// <summary>
    /// The user associated with this transaction.
    /// </summary>
    public required Guid UserId { get; init; }

    /// <summary>
    /// Navigation property to the user.
    /// </summary>
    public User? User { get; init; }

    /// <summary>
    /// The credit affected by this transaction (if applicable).
    /// </summary>
    public Guid? CreditId { get; init; }

    /// <summary>
    /// Navigation property to the credit.
    /// </summary>
    public Credit? Credit { get; init; }

    /// <summary>
    /// Type of transaction.
    /// </summary>
    public required CreditTransactionType Type { get; init; }

    /// <summary>
    /// Change in credit balance (+1 for grant/refund, -1 for use/expire).
    /// </summary>
    public required int Amount { get; init; }

    /// <summary>
    /// User's credit balance after this transaction.
    /// </summary>
    public required int BalanceAfter { get; init; }

    /// <summary>
    /// When this transaction occurred.
    /// </summary>
    public required DateTimeOffset Timestamp { get; init; }

    /// <summary>
    /// Description of the transaction.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// Related quiz ID (for use/refund transactions).
    /// </summary>
    public Guid? QuizId { get; init; }

    /// <summary>
    /// External reference (e.g., Stripe payment ID).
    /// </summary>
    public string? ExternalReference { get; init; }
}
