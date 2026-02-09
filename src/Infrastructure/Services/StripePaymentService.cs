using System.Globalization;

using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SharedKernel;
using SharedKernel.Errors;

using Stripe;
using Stripe.Checkout;

namespace Infrastructure.Services;

internal sealed partial class StripePaymentService : IPaymentService
{
    private readonly StripeOptions _options;
    private readonly ICreditService _creditService;
    private readonly ILogger<StripePaymentService> _logger;

    // Predefined credit packages based on business rules:
    // - 1 credit = 10 SEK
    // - 5 credits = 40 SEK (bulk discount)
    private static readonly IReadOnlyList<CreditPackage> CreditPackages =
    [
        new CreditPackage
        {
            Id = "single",
            Name = "Single Credit",
            Credits = 1,
            PriceInCents = 1000, // 10 SEK
            Currency = "sek",
            Description = "Generate 1 quiz",
            IsBestValue = false
        },
        new CreditPackage
        {
            Id = "pack5",
            Name = "5 Credit Pack",
            Credits = 5,
            PriceInCents = 4000, // 40 SEK (20% discount)
            Currency = "sek",
            Description = "Generate 5 quizzes - Save 20%!",
            IsBestValue = true
        },
        new CreditPackage
        {
            Id = "pack10",
            Name = "10 Credit Pack",
            Credits = 10,
            PriceInCents = 7500, // 75 SEK (25% discount)
            Currency = "sek",
            Description = "Generate 10 quizzes - Save 25%!",
            IsBestValue = false
        }
    ];

    public StripePaymentService(
        IOptions<StripeOptions> options,
        ICreditService creditService,
        ILogger<StripePaymentService> logger)
    {
        _options = options.Value;
        _creditService = creditService;
        _logger = logger;

        // Configure Stripe with secret key
        StripeConfiguration.ApiKey = _options.SecretKey;
    }

    public IReadOnlyList<CreditPackage> GetCreditPackages() => CreditPackages;

    public string GetPublishableKey() => _options.PublishableKey;

    public async Task<Result<CheckoutSessionResult>> CreateCheckoutSessionAsync(
        Guid userId,
        string packageId,
        CancellationToken cancellationToken = default)
    {
        var package = CreditPackages.FirstOrDefault(p => p.Id == packageId);
        if (package is null)
        {
            LogInvalidPackageRequested(packageId);
            return Result.Failure<CheckoutSessionResult>(PaymentErrors.InvalidPackage);
        }

        try
        {
            var sessionService = new SessionService();

            var sessionOptions = new SessionCreateOptions
            {
                PaymentMethodTypes = ["card"],
                LineItems =
                [
                    new SessionLineItemOptions
                    {
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = package.Currency,
                            UnitAmount = package.PriceInCents,
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = package.Name,
                                Description = package.Description
                            }
                        },
                        Quantity = 1
                    }
                ],
                Mode = "payment",
                SuccessUrl = $"{_options.FrontendBaseUrl}credits/success?session_id={{CHECKOUT_SESSION_ID}}",
                CancelUrl = $"{_options.FrontendBaseUrl}credits/cancel",
                Metadata = new Dictionary<string, string>
                {
                    ["user_id"] = userId.ToString(),
                    ["package_id"] = package.Id,
                    ["credits"] = package.Credits.ToString(CultureInfo.InvariantCulture)
                },
                CustomerEmail = null, // Could be set if we have the user's email
                ExpiresAt = DateTime.UtcNow.AddMinutes(30)
            };

            var session = await sessionService.CreateAsync(sessionOptions, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            LogCheckoutSessionCreated(session.Id, userId, packageId);

            return new CheckoutSessionResult
            {
                SessionId = session.Id,
                Url = new Uri(session.Url)
            };
        }
        catch (StripeException ex)
        {
            LogStripeCheckoutError(ex, userId);
            return Result.Failure<CheckoutSessionResult>(PaymentErrors.CheckoutFailed);
        }
    }

    public async Task<Result<WebhookProcessingResult>> ProcessWebhookAsync(
        string payload,
        string signature,
        CancellationToken cancellationToken = default)
    {
        Event stripeEvent;

        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                payload,
                signature,
                _options.WebhookSecret);
        }
        catch (StripeException ex)
        {
            LogWebhookVerificationFailed(ex);
            return Result.Failure<WebhookProcessingResult>(PaymentErrors.WebhookVerificationFailed);
        }

        LogProcessingWebhookEvent(stripeEvent.Type);

        // Handle checkout.session.completed event
        if (stripeEvent.Type == EventTypes.CheckoutSessionCompleted)
        {
            var session = stripeEvent.Data.Object as Session;
            if (session is null)
            {
                LogCheckoutSessionDeserializationFailed();
                return Result.Failure<WebhookProcessingResult>(PaymentErrors.WebhookProcessingFailed);
            }

            return await HandleCheckoutCompletedAsync(session, cancellationToken).ConfigureAwait(false);
        }

        // Other event types we might want to handle in the future:
        // - payment_intent.payment_failed
        // - customer.subscription.* (if we add subscriptions)

        return new WebhookProcessingResult
        {
            Handled = false,
            EventType = stripeEvent.Type
        };
    }

    private async Task<Result<WebhookProcessingResult>> HandleCheckoutCompletedAsync(
        Session session,
        CancellationToken cancellationToken)
    {
        // Extract metadata
        if (!session.Metadata.TryGetValue("user_id", out var userIdString) ||
            !Guid.TryParse(userIdString, out var userId))
        {
            LogInvalidUserIdInMetadata(session.Id);
            return Result.Failure<WebhookProcessingResult>(PaymentErrors.InvalidMetadata);
        }

        if (!session.Metadata.TryGetValue("credits", out var creditsString) ||
            !int.TryParse(creditsString, out var credits))
        {
            LogInvalidCreditsInMetadata(session.Id);
            return Result.Failure<WebhookProcessingResult>(PaymentErrors.InvalidMetadata);
        }

        var packageId = session.Metadata.GetValueOrDefault("package_id", "unknown");

        // Grant credits to user
        var totalCreditsGranted = 0;
        for (var i = 0; i < credits; i++)
        {
            var result = await _creditService
                .GrantCreditAsync(userId, "purchase", externalReference: session.PaymentIntentId, ct: cancellationToken)
                .ConfigureAwait(false);

            if (result.IsSuccess)
            {
                totalCreditsGranted++;
            }
            else
            {
                LogCreditGrantFailed(i + 1, credits, userId, result.ApplicationError.Message);
            }
        }

        LogCreditsGranted(totalCreditsGranted, credits, userId, session.PaymentIntentId);

        return new WebhookProcessingResult
        {
            Handled = true,
            EventType = EventTypes.CheckoutSessionCompleted,
            UserId = userId,
            CreditsGranted = totalCreditsGranted
        };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Invalid package ID requested: {PackageId}")]
    private partial void LogInvalidPackageRequested(string packageId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Created checkout session {SessionId} for user {UserId}, package {PackageId}")]
    private partial void LogCheckoutSessionCreated(string sessionId, Guid userId, string packageId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Stripe error creating checkout session for user {UserId}")]
    private partial void LogStripeCheckoutError(Exception ex, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Webhook signature verification failed")]
    private partial void LogWebhookVerificationFailed(Exception ex);

    [LoggerMessage(Level = LogLevel.Information, Message = "Processing Stripe webhook event: {EventType}")]
    private partial void LogProcessingWebhookEvent(string eventType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to deserialize checkout session from webhook")]
    private partial void LogCheckoutSessionDeserializationFailed();

    [LoggerMessage(Level = LogLevel.Error, Message = "Missing or invalid user_id in session metadata: {SessionId}")]
    private partial void LogInvalidUserIdInMetadata(string sessionId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Missing or invalid credits in session metadata: {SessionId}")]
    private partial void LogInvalidCreditsInMetadata(string sessionId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to grant credit {CreditNumber} of {TotalCredits} to user {UserId}: {Error}")]
    private partial void LogCreditGrantFailed(int creditNumber, int totalCredits, Guid userId, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted {CreditsGranted}/{TotalCredits} credits to user {UserId} for payment {PaymentIntentId}")]
    private partial void LogCreditsGranted(int creditsGranted, int totalCredits, Guid userId, string? paymentIntentId);
}
