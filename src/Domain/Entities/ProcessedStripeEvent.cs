namespace Domain.Entities;

/// <summary>
/// Records a Stripe checkout session whose credits have been granted. The session id is the
/// primary key, so a redelivered webhook cannot grant the same purchase twice. It also serves as
/// the purchase record: what was bought, what was paid, and the buyer's recorded consent.
/// </summary>
public class ProcessedStripeEvent
{
    public required string CheckoutSessionId { get; init; }
    public required string EventId { get; init; }
    public required Guid UserId { get; init; }
    public required int CreditsGranted { get; init; }
    public DateTimeOffset ProcessedAt { get; init; } = DateTimeOffset.UtcNow;

    public string? PackageId { get; init; }

    /// <summary>
    /// Amount paid in the currency's minor unit (öre for SEK), from the Stripe session.
    /// </summary>
    public long? AmountTotal { get; init; }

    public string? Currency { get; init; }

    /// <summary>
    /// When the buyer agreed to immediate delivery and acknowledged losing the right of
    /// withdrawal. Null for purchases made before consent was recorded.
    /// </summary>
    public DateTimeOffset? WithdrawalWaiverAcceptedAt { get; init; }

    /// <summary>
    /// Version (date) of the terms that were shown when the buyer gave consent.
    /// </summary>
    public string? TermsVersion { get; init; }
}
