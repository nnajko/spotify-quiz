using System.Globalization;
using System.Text;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Application.Features.Contact.Commands;

/// <summary>
/// "Tyck till": short feedback with an optional rating. Stored with the contact messages so it
/// shows up in the admin inbox (with its own kind), and works without an account.
/// </summary>
public sealed record SendFeedbackCommand : ICommand
{
    public string? Message { get; init; }

    /// <summary>1 (🙁) to 4 (😍), optional.</summary>
    public int? Rating { get; init; }

    /// <summary>Only used when not signed in; signed-in users get their account email.</summary>
    public string? Email { get; init; }

    /// <summary>The page the feedback was sent from. Any query string or fragment is dropped.</summary>
    public string? PagePath { get; init; }

    /// <summary>"mobile" or "desktop".</summary>
    public string? DeviceKind { get; init; }

    /// <summary>Honeypot field - bots fill it, people don't see it.</summary>
    public string? Website { get; init; }

    /// <summary>Client IP address for rate limiting (set by the endpoint).</summary>
    public string? ClientIp { get; init; }
}

internal sealed class SendFeedbackCommandValidator : AbstractValidator<SendFeedbackCommand>
{
    public const int MaxMessageLength = 2000;

    public SendFeedbackCommandValidator()
    {
        RuleFor(x => x.Message).MaximumLength(MaxMessageLength);

        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.Message) || x.Rating is not null)
            .WithMessage("Write something or pick a rating.");

        RuleFor(x => x.Rating).InclusiveBetween(1, ContactMessage.MaxRating).When(x => x.Rating is not null);

        RuleFor(x => x.Email)
            .MaximumLength(254)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.PagePath)
            .MaximumLength(500)
            .Must(p => p!.StartsWith('/'))
            .When(x => !string.IsNullOrEmpty(x.PagePath))
            .WithMessage("The page must be a site path.");

        RuleFor(x => x.DeviceKind)
            .Must(d => d is "mobile" or "desktop")
            .When(x => x.DeviceKind is not null)
            .WithMessage("Device must be 'mobile' or 'desktop'.");
    }
}

internal sealed partial class SendFeedbackCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IEmailService emailService,
    IContactEmailSettings emailSettings,
    IRateLimitService rateLimitService,
    ILogger<SendFeedbackCommandHandler> logger
) : ICommandHandler<SendFeedbackCommand>
{
    internal const int MaxSubmissionsPerHour = 5;
    private const int RateLimitWindowMinutes = 60;
    private const string RateLimitKey = "feedback";

    public async Task<Result> Handle(SendFeedbackCommand command, CancellationToken cancellationToken = default)
    {
        // Bots and floods get a silent success, like the contact form
        if (!string.IsNullOrWhiteSpace(command.Website))
        {
            return Result.Success();
        }

        if (!string.IsNullOrEmpty(command.ClientIp)
            && !rateLimitService.TryAcquire(RateLimitKey, command.ClientIp, MaxSubmissionsPerHour, RateLimitWindowMinutes))
        {
            LogRateLimited(command.ClientIp);
            return Result.Success();
        }

        var email = command.Email?.Trim() ?? string.Empty;
        if (currentUser.UserId is { } userId)
        {
            email = await context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Email)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false) ?? email;
        }

        var message = new ContactMessage
        {
            Kind = ContactMessageKind.Feedback,
            Email = email,
            Message = command.Message?.Trim() ?? string.Empty,
            Rating = command.Rating,
            PagePath = CleanPagePath(command.PagePath),
            DeviceKind = command.DeviceKind,
            ClientIp = command.ClientIp
        };

        context.ContactMessages.Add(message);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogFeedbackSaved(message.Id, message.Rating);

        // The notification uses the sender as reply-to, so anonymous feedback only lands in the inbox
        if (emailSettings.SendEmailNotifications && email.Length > 0)
        {
            _ = emailService.SendContactEmailAsync(email, NotificationText(message), command.ClientIp, CancellationToken.None);
        }

        return Result.Success();
    }

    /// <summary>The path only: query strings and fragments can carry tokens, codes or emails.</summary>
    internal static string? CleanPagePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var end = path.IndexOfAny(['?', '#']);
        var clean = (end >= 0 ? path[..end] : path).Trim();
        if (clean.Length == 0 || clean[0] != '/')
        {
            return null;
        }

        return clean.Length > ContactMessage.MaxPagePathLength ? clean[..ContactMessage.MaxPagePathLength] : clean;
    }

    private static string NotificationText(ContactMessage message)
    {
        var text = new StringBuilder("[Tyck till]");
        if (message.Rating is { } rating)
        {
            text.Append(CultureInfo.InvariantCulture, $" Betyg {rating}/{ContactMessage.MaxRating}");
        }

        if (message.PagePath is not null)
        {
            text.Append(CultureInfo.InvariantCulture, $" · {message.PagePath}");
        }

        if (message.DeviceKind is not null)
        {
            text.Append(CultureInfo.InvariantCulture, $" · {message.DeviceKind}");
        }

        return text.Append("\n\n").Append(message.Message).ToString();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rate limited feedback from IP {ClientIp}")]
    private partial void LogRateLimited(string clientIp);

    [LoggerMessage(Level = LogLevel.Information, Message = "Feedback {MessageId} saved (rating {Rating})")]
    private partial void LogFeedbackSaved(Guid messageId, int? rating);
}
