namespace Application.Common.DTOs;

/// <summary>
/// Everything an order confirmation needs: the purchase, the recorded consent and the seller's
/// identity (distansavtalslagen 3 kap. 2 §: confirmation on a durable medium).
/// </summary>
public sealed record OrderConfirmationEmailDto
{
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string PackageName { get; init; }
    public required int Credits { get; init; }

    /// <summary>
    /// Amount paid in the currency's minor unit (öre for SEK), as reported by Stripe.
    /// </summary>
    public required long AmountMinor { get; init; }

    public required string Currency { get; init; }
    public required DateTimeOffset PurchasedAt { get; init; }
    public required string OrderReference { get; init; }
    public required int CreditValidityYears { get; init; }

    /// <summary>
    /// When the buyer waived the right of withdrawal; null for purchases made before consent was recorded.
    /// </summary>
    public DateTimeOffset? WithdrawalWaiverAcceptedAt { get; init; }

    public required string SellerName { get; init; }
    public string? SellerEmail { get; init; }
    public string? SellerAddress { get; init; }
    public string? OrgNumber { get; init; }
}
