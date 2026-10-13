using SharedKernel;

namespace Application.Common.Interfaces;

/// <summary>
/// Represents a credit package available for purchase.
/// </summary>
public sealed record CreditPackage
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Credits { get; init; }
    public required int PriceInCents { get; init; }
    public required string Currency { get; init; }
    public string? Description { get; init; }
    public bool IsBestValue { get; init; }
}

/// <summary>
/// Result of creating a checkout session.
/// </summary>
public sealed record CheckoutSessionResult
{
    public required string SessionId { get; init; }
    public required Uri Url { get; init; }
}

/// <summary>
/// Result of processing a webhook event.
/// </summary>
public sealed record WebhookProcessingResult
{
    public required bool Handled { get; init; }
    public string? EventType { get; init; }
    public Guid? UserId { get; init; }
    public int? CreditsGranted { get; init; }
}

/// <summary>
/// Service for handling payments and credit purchases.
/// </summary>
public interface IPaymentService
{
    /// <summary>
    /// Gets the available credit packages.
    /// </summary>
    IReadOnlyList<CreditPackage> GetCreditPackages();

    /// <summary>
    /// Creates a checkout session for purchasing credits.
    /// </summary>
    /// <param name="userId">The user making the purchase.</param>
    /// <param name="packageId">The credit package to purchase.</param>
    /// <param name="withdrawalWaiverAcceptedAt">
    /// When the buyer agreed to immediate delivery and acknowledged losing the right of
    /// withdrawal (distansavtalslagen 2 kap. 11 § p. 11). Recorded on the purchase.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The checkout session details including the URL to redirect to.</returns>
    Task<Result<CheckoutSessionResult>> CreateCheckoutSessionAsync(
        Guid userId,
        string packageId,
        DateTimeOffset withdrawalWaiverAcceptedAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Processes a webhook event from the payment provider.
    /// </summary>
    /// <param name="payload">The raw webhook payload.</param>
    /// <param name="signature">The webhook signature for verification.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<Result<WebhookProcessingResult>> ProcessWebhookAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the publishable key for client-side use.
    /// </summary>
    string GetPublishableKey();
}