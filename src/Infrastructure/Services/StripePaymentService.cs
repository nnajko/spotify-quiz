using System.Globalization;

using Application.Common.Constants;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using Infrastructure.Data;
using Infrastructure.Options;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Npgsql;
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
    private readonly ApplicationDbContext _dbContext;
    private readonly IEmailService _emailService;
    private readonly LegalOptions _legalOptions;
    private readonly ILogger<StripePaymentService> _logger;

    // The order confirmation is best-effort: a slow mail server must not hold up the webhook.
    private static readonly TimeSpan OrderEmailTimeout = TimeSpan.FromSeconds(15);

    // Predefined credit packages. The single pack is priced to cover Stripe's fixed fee;
    // larger packs carry the volume discount:
    // - 1 credit = 19 SEK
    // - 5 credits = 59 SEK (~11.80 SEK per quiz)
    // - 10 credits = 99 SEK (~9.90 SEK per quiz)
    private static readonly IReadOnlyList<CreditPackage> CreditPackages =
    [
        new CreditPackage
        {
            Id = "single",
            Name = "1x quiz",
            Credits = 1,
            PriceInCents = 1900, // 19 SEK
            Currency = "sek",
            Description = "Generera 1 quiz",
            IsBestValue = false
        },
        new CreditPackage
        {
            Id = "pack5",
            Name = "5x quiz",
            Credits = 5,
            PriceInCents = 5900, // 59 SEK
            Currency = "sek",
            Description = "Generera 5 quiz",
            IsBestValue = false
        },
        new CreditPackage
        {
            Id = "pack10",
            Name = "10x quiz",
            Credits = 10,
            PriceInCents = 9900, // 99 SEK
            Currency = "sek",
            Description = "Generera 10 quiz",
            IsBestValue = true
        }
    ];

    public StripePaymentService(
        IOptions<StripeOptions> options,
        ICreditService creditService,
        ApplicationDbContext dbContext,
        IEmailService emailService,
        IOptions<LegalOptions> legalOptions,
        ILogger<StripePaymentService> logger)
    {
        _options = options.Value;
        _creditService = creditService;
        _dbContext = dbContext;
        _emailService = emailService;
        _legalOptions = legalOptions.Value;
        _logger = logger;

        // Configure Stripe with secret key
        StripeConfiguration.ApiKey = _options.SecretKey;
    }

    public IReadOnlyList<CreditPackage> GetCreditPackages() => CreditPackages;

    public string GetPublishableKey() => _options.PublishableKey;

    public async Task<Result<CheckoutSessionResult>> CreateCheckoutSessionAsync(
        Guid userId,
        string packageId,
        DateTimeOffset withdrawalWaiverAcceptedAt,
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
                // Payment methods are managed dynamically via the Stripe Dashboard.
                // This enables Google Pay, Apple Pay, Klarna, Swish, etc. automatically.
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
                    ["credits"] = package.Credits.ToString(CultureInfo.InvariantCulture),
                    // Consent record (distansavtalslagen 2 kap. 11 § p. 11), copied to the purchase.
                    ["withdrawal_waiver_at"] = withdrawalWaiverAcceptedAt.ToString("O", CultureInfo.InvariantCulture),
                    ["terms_version"] = LegalConstants.TermsVersion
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
            // Don't reject events whose API version differs from Stripe.net's pinned version:
            // a dashboard/library version drift would otherwise drop every webhook (no credits).
            stripeEvent = EventUtility.ConstructEvent(
                payload,
                signature,
                _options.WebhookSecret,
                throwOnApiVersionMismatch: false);
        }
        catch (StripeException ex)
        {
            LogWebhookVerificationFailed(ex);
            return Result.Failure<WebhookProcessingResult>(PaymentErrors.WebhookVerificationFailed);
        }

        LogProcessingWebhookEvent(stripeEvent.Type);

        // checkout.session.completed fires for card payments (paid immediately) and for delayed
        // payment methods (still unpaid). The latter are granted on async_payment_succeeded.
        if (stripeEvent.Type is EventTypes.CheckoutSessionCompleted or EventTypes.CheckoutSessionAsyncPaymentSucceeded)
        {
            if (stripeEvent.Data.Object is not Session session)
            {
                LogCheckoutSessionDeserializationFailed();
                return Result.Failure<WebhookProcessingResult>(PaymentErrors.WebhookProcessingFailed);
            }

            if (session.PaymentStatus != "paid")
            {
                LogCheckoutSessionNotPaid(session.Id, session.PaymentStatus);
                return new WebhookProcessingResult
                {
                    Handled = false,
                    EventType = stripeEvent.Type
                };
            }

            return await HandleCheckoutPaidAsync(stripeEvent, session, cancellationToken).ConfigureAwait(false);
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

    private async Task<Result<WebhookProcessingResult>> HandleCheckoutPaidAsync(
        Event stripeEvent,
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
            !int.TryParse(creditsString, out var credits) ||
            credits <= 0)
        {
            LogInvalidCreditsInMetadata(session.Id);
            return Result.Failure<WebhookProcessingResult>(PaymentErrors.InvalidMetadata);
        }

        // Stripe redelivers webhooks (timeouts, 5xx, manual resend). Skip sessions already granted.
        var alreadyProcessed = await _dbContext.ProcessedStripeEvents
            .AnyAsync(e => e.CheckoutSessionId == session.Id, cancellationToken)
            .ConfigureAwait(false);

        if (alreadyProcessed)
        {
            LogDuplicateCheckoutSession(session.Id, stripeEvent.Id);
            return DuplicateResult(stripeEvent, userId);
        }

        // Staged on the same DbContext as the credits, so GrantCreditsAsync's single SaveChanges
        // commits the idempotency record and every credit together. The primary key on the
        // session id rejects a concurrent duplicate delivery.
        session.Metadata.TryGetValue("package_id", out var packageId);
        session.Metadata.TryGetValue("terms_version", out var termsVersion);
        DateTimeOffset? waiverAcceptedAt =
            session.Metadata.TryGetValue("withdrawal_waiver_at", out var waiverString)
            && DateTimeOffset.TryParse(waiverString, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsedWaiver)
                ? parsedWaiver
                : null;

        var purchase = new ProcessedStripeEvent
        {
            CheckoutSessionId = session.Id,
            EventId = stripeEvent.Id,
            UserId = userId,
            CreditsGranted = credits,
            PackageId = packageId,
            AmountTotal = session.AmountTotal,
            Currency = session.Currency,
            WithdrawalWaiverAcceptedAt = waiverAcceptedAt,
            TermsVersion = termsVersion
        };
        _dbContext.ProcessedStripeEvents.Add(purchase);

        try
        {
            var result = await _creditService
                .GrantCreditsAsync(userId, "purchase", credits, externalReference: session.PaymentIntentId, ct: cancellationToken)
                .ConfigureAwait(false);

            if (result.IsFailure)
            {
                LogCreditGrantFailed(userId, credits, result.ApplicationError.Message);
                return Result.Failure<WebhookProcessingResult>(PaymentErrors.WebhookProcessingFailed);
            }
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _dbContext.ChangeTracker.Clear();
            LogDuplicateCheckoutSession(session.Id, stripeEvent.Id);
            return DuplicateResult(stripeEvent, userId);
        }

        LogCreditsGranted(credits, userId, session.PaymentIntentId);

        // Only reached on the first, successful grant, so the confirmation is sent once per purchase.
        await SendOrderConfirmationAsync(purchase).ConfigureAwait(false);

        return new WebhookProcessingResult
        {
            Handled = true,
            EventType = stripeEvent.Type,
            UserId = userId,
            CreditsGranted = credits
        };
    }

    /// <summary>
    /// Sends the order confirmation required by distansavtalslagen 3 kap. 2 §. Never throws: the
    /// credits are already granted, and a mail failure must not make Stripe retry the webhook.
    /// </summary>
    private async Task SendOrderConfirmationAsync(ProcessedStripeEvent purchase)
    {
        try
        {
            var user = await _dbContext.Users
                .AsNoTracking()
                .Where(u => u.Id == purchase.UserId)
                .Select(u => new { u.Email, u.FirstName, u.LanguagePreference })
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);

            if (user is null)
            {
                LogOrderConfirmationSkipped(purchase.CheckoutSessionId);
                return;
            }

            var packageName = CreditPackages.FirstOrDefault(p => p.Id == purchase.PackageId)?.Name
                              ?? $"{purchase.CreditsGranted.ToString(CultureInfo.InvariantCulture)} credits";

            var order = new OrderConfirmationEmailDto
            {
                Email = user.Email,
                FirstName = user.FirstName,
                PackageName = packageName,
                Credits = purchase.CreditsGranted,
                AmountMinor = purchase.AmountTotal ?? 0,
                Currency = purchase.Currency ?? "sek",
                PurchasedAt = purchase.ProcessedAt,
                OrderReference = purchase.CheckoutSessionId,
                CreditValidityYears = (int)(Credit.DefaultExpirationPeriod.TotalDays / 365),
                WithdrawalWaiverAcceptedAt = purchase.WithdrawalWaiverAcceptedAt,
                SellerName = _legalOptions.SellerName,
                SellerEmail = NullIfBlank(_legalOptions.SellerEmail),
                SellerAddress = NullIfBlank(_legalOptions.SellerAddress),
                OrgNumber = NullIfBlank(_legalOptions.OrgNumber)
            };

            using var timeout = new CancellationTokenSource(OrderEmailTimeout);
            var result = await _emailService
                .SendOrderConfirmationEmailAsync(order, user.LanguagePreference, timeout.Token)
                .ConfigureAwait(false);

            if (result.IsFailure)
            {
                LogOrderConfirmationFailed(purchase.CheckoutSessionId, result.ApplicationError.Message);
            }
        }
#pragma warning disable CA1031 // Any failure here must not fail the already-committed credit grant
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogOrderConfirmationFailed(purchase.CheckoutSessionId, ex.Message);
        }
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static WebhookProcessingResult DuplicateResult(Event stripeEvent, Guid userId) => new()
    {
        Handled = true,
        EventType = stripeEvent.Type,
        UserId = userId,
        CreditsGranted = 0
    };

    [LoggerMessage(Level = LogLevel.Error, Message = "Order confirmation for checkout session {SessionId} could not be sent: {Error}")]
    private partial void LogOrderConfirmationFailed(string sessionId, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Order confirmation for checkout session {SessionId} skipped: user not found")]
    private partial void LogOrderConfirmationSkipped(string sessionId);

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

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to grant {TotalCredits} credits to user {UserId}: {Error}")]
    private partial void LogCreditGrantFailed(Guid userId, int totalCredits, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted {CreditsGranted} credits to user {UserId} for payment {PaymentIntentId}")]
    private partial void LogCreditsGranted(int creditsGranted, Guid userId, string? paymentIntentId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Checkout session {SessionId} already processed; ignoring event {EventId}")]
    private partial void LogDuplicateCheckoutSession(string sessionId, string eventId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Checkout session {SessionId} completed with payment status {PaymentStatus}; waiting for payment before granting credits")]
    private partial void LogCheckoutSessionNotPaid(string sessionId, string paymentStatus);
}