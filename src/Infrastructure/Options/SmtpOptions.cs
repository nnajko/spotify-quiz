using FluentValidation;

namespace Infrastructure.Options;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    /// <summary>
    /// SMTP server hostname (e.g., "smtp.gmail.com").
    /// </summary>
    public required string Host { get; init; }

    /// <summary>
    /// SMTP server port (e.g., 587 for TLS, 465 for SSL).
    /// </summary>
    public required int Port { get; init; }

    /// <summary>
    /// SMTP authentication username.
    /// </summary>
    public required string Username { get; init; }

    /// <summary>
    /// SMTP authentication password or app-specific password.
    /// </summary>
    public required string Password { get; init; }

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
    /// Whether to use SSL/TLS for the connection.
    /// </summary>
    public bool UseSsl { get; init; } = true;

    /// <summary>
    /// Whether to send email notifications for contact form submissions.
    /// Default is false (messages stored in database only).
    /// </summary>
    public bool SendEmailNotifications { get; init; }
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

        RuleFor(x => x.Username)
            .NotEmpty()
            .WithMessage("SMTP Username is required");

        RuleFor(x => x.Password)
            .NotEmpty()
            .WithMessage("SMTP Password is required");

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
    }
}
