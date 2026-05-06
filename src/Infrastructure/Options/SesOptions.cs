using FluentValidation;

namespace Infrastructure.Options;

public sealed class SesOptions
{
    public const string SectionName = "Ses";

    /// <summary>
    /// AWS access key ID for SES authentication.
    /// </summary>
    public required string AccessKey { get; init; }

    /// <summary>
    /// AWS secret access key for SES authentication.
    /// </summary>
    public required string SecretKey { get; init; }

    /// <summary>
    /// AWS region for SES (e.g., "eu-north-1", "eu-west-1").
    /// </summary>
    public required string Region { get; init; }

    /// <summary>
    /// Verified email address to send from.
    /// </summary>
    public required string FromEmail { get; init; }

    /// <summary>
    /// Display name for the sender.
    /// </summary>
    public required string FromName { get; init; }

    /// <summary>
    /// Email address to receive contact form submissions.
    /// </summary>
    public required string ToEmail { get; init; }

    /// <summary>
    /// Whether to send email notifications for contact form submissions.
    /// Default is false (messages stored in database only).
    /// </summary>
    public bool SendEmailNotifications { get; init; }

    /// <summary>
    /// Frontend base URL for generating links in emails (e.g., password reset).
    /// </summary>
    public required Uri FrontendBaseUrl { get; init; }
}

internal sealed class SesOptionsValidation : AbstractValidator<SesOptions>
{
    public SesOptionsValidation()
    {
        RuleFor(x => x.AccessKey)
            .NotEmpty()
            .WithMessage("AWS Access Key is required");

        RuleFor(x => x.SecretKey)
            .NotEmpty()
            .WithMessage("AWS Secret Key is required");

        RuleFor(x => x.Region)
            .NotEmpty()
            .WithMessage("AWS Region is required");

        RuleFor(x => x.FromEmail)
            .NotEmpty()
            .EmailAddress()
            .WithMessage("FromEmail must be a valid email address");

        RuleFor(x => x.FromName)
            .NotEmpty()
            .WithMessage("FromName is required");

        RuleFor(x => x.ToEmail)
            .NotEmpty()
            .EmailAddress()
            .WithMessage("ToEmail must be a valid email address");

        RuleFor(x => x.FrontendBaseUrl)
            .NotNull()
            .Must(x => x.IsAbsoluteUri)
            .WithMessage("FrontendBaseUrl must be a valid absolute URL");
    }
}