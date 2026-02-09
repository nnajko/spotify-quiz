using FluentValidation;

namespace Infrastructure.Options;

public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    /// <summary>
    /// Stripe secret API key (sk_test_... or sk_live_...).
    /// </summary>
    public required string SecretKey { get; init; }

    /// <summary>
    /// Stripe publishable key for client-side use (pk_test_... or pk_live_...).
    /// </summary>
    public required string PublishableKey { get; init; }

    /// <summary>
    /// Webhook signing secret for verifying Stripe webhooks (whsec_...).
    /// </summary>
    public required string WebhookSecret { get; init; }

    /// <summary>
    /// Base URL for success/cancel redirects (e.g., "https://localhost:5173").
    /// </summary>
    public required Uri FrontendBaseUrl { get; init; }
}

internal sealed class StripeOptionsValidation : AbstractValidator<StripeOptions>
{
    public StripeOptionsValidation()
    {
        RuleFor(x => x.SecretKey)
            .NotEmpty()
            .Must(x => x.StartsWith("sk_", StringComparison.Ordinal))
            .WithMessage("SecretKey must be a valid Stripe secret key (starts with 'sk_')");

        RuleFor(x => x.PublishableKey)
            .NotEmpty()
            .Must(x => x.StartsWith("pk_", StringComparison.Ordinal))
            .WithMessage("PublishableKey must be a valid Stripe publishable key (starts with 'pk_')");

        RuleFor(x => x.WebhookSecret)
            .NotEmpty()
            .Must(x => x.StartsWith("whsec_", StringComparison.Ordinal))
            .WithMessage("WebhookSecret must be a valid Stripe webhook secret (starts with 'whsec_')");

        RuleFor(x => x.FrontendBaseUrl)
            .NotNull()
            .Must(x => x.IsAbsoluteUri)
            .WithMessage("FrontendBaseUrl must be a valid absolute URL");
    }
}
