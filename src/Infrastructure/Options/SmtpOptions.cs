using FluentValidation;

namespace Infrastructure.Options;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    /// <summary>
    /// SMTP server host name (e.g., "localhost" for a local MTA, or "mail.quizlas.se").
    /// </summary>
    public required string Host { get; init; }

    /// <summary>
    /// SMTP server port. 25 = plain SMTP (STARTTLS if offered), 465 = implicit TLS (SMTPS).
    /// </summary>
    public int Port { get; init; } = 25;

    /// <summary>
    /// SMTP username. Leave empty if the server does not require authentication (e.g., local relay on port 25).
    /// </summary>
    public string? Username { get; init; }

    /// <summary>
    /// SMTP password. Only used when <see cref="Username"/> is set.
    /// </summary>
    public string? Password { get; init; }

    /// <summary>
    /// Whether to use TLS. Port 465 connects with implicit TLS; other ports upgrade via STARTTLS when offered.
    /// When false, the connection is never encrypted.
    /// </summary>
    public bool UseSsl { get; init; } = true;

    /// <summary>
    /// Email address to send from.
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

internal sealed class SmtpOptionsValidation : AbstractValidator<SmtpOptions>
{
    public SmtpOptionsValidation()
    {
        RuleFor(x => x.Host)
            .NotEmpty()
            .WithMessage("SMTP Host is required");

        RuleFor(x => x.Port)
            .InclusiveBetween(1, 65535)
            .WithMessage("SMTP Port must be between 1 and 65535");

        RuleFor(x => x.Password)
            .NotEmpty()
            .When(x => !string.IsNullOrEmpty(x.Username))
            .WithMessage("SMTP Password is required when Username is set");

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
