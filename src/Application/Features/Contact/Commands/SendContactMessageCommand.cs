using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Application.Features.Contact.Commands;

public sealed record SendContactMessageCommand : ICommand
{
    /// <summary>
    /// The email address of the person submitting the contact form.
    /// </summary>
    public required string Email { get; init; }

    /// <summary>
    /// The message content.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Honeypot field - should be empty for legitimate submissions.
    /// Bots often fill this hidden field.
    /// </summary>
    public string? Website { get; init; }

    /// <summary>
    /// Client IP address for rate limiting (set by endpoint).
    /// </summary>
    public string? ClientIp { get; init; }
}

internal sealed partial class SendContactMessageCommandHandler(
    IApplicationDbContext context,
    IEmailService emailService,
    IContactEmailSettings emailSettings,
    IRateLimitService rateLimitService,
    ILogger<SendContactMessageCommandHandler> logger
) : ICommandHandler<SendContactMessageCommand>
{
    private const int MaxSubmissionsPerHour = 3;
    private const int RateLimitWindowMinutes = 60;
    private const string RateLimitKey = "contact";

    public async Task<Result> Handle(SendContactMessageCommand command, CancellationToken cancellationToken = default)
    {
        // Check honeypot - if filled, silently succeed (bot detected)
        if (!string.IsNullOrWhiteSpace(command.Website))
        {
            LogHoneypotTriggered(command.Email);
            // Return success to not reveal bot detection
            return Result.Success();
        }

        // Rate limit check - limits both stored messages and email notifications
        if (!string.IsNullOrEmpty(command.ClientIp)
            && !rateLimitService.TryAcquire(RateLimitKey, command.ClientIp, MaxSubmissionsPerHour, RateLimitWindowMinutes))
        {
            LogRateLimited(command.ClientIp);
            // Return success to not reveal rate limiting to potential bots
            return Result.Success();
        }

        // Always store in database
        var contactMessage = new ContactMessage
        {
            Email = command.Email,
            Message = command.Message,
            ClientIp = command.ClientIp
        };

        context.ContactMessages.Add(contactMessage);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        LogContactMessageSaved(command.Email, contactMessage.Id);

        // Optionally send email notification
        if (emailSettings.SendEmailNotifications)
        {
            LogSendingEmailNotification(command.Email);
            // Fire and forget - don't fail the request if email fails
            _ = emailService.SendContactEmailAsync(
                command.Email,
                command.Message,
                command.ClientIp,
                CancellationToken.None);
        }

        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Honeypot triggered for contact form submission from {Email}")]
    private partial void LogHoneypotTriggered(string email);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rate limited contact form submission from IP {ClientIp}")]
    private partial void LogRateLimited(string clientIp);

    [LoggerMessage(Level = LogLevel.Information, Message = "Contact message saved from {Email} with ID {MessageId}")]
    private partial void LogContactMessageSaved(string email, Guid messageId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending email notification for contact form submission from {Email}")]
    private partial void LogSendingEmailNotification(string email);
}