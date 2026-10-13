using System.Security.Cryptography;

using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Features.Users.Commands;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Reengagement.Commands;

/// <summary>
/// Sends the re-engagement email to one queued recipient: fresh verification token, email, and
/// (only after a successful send) the one-time bonus credit. Run by the background job, one
/// recipient per DI scope so a failure can't leak tracked state into the next recipient.
/// </summary>
public sealed record ProcessReengagementRecipientCommand : ICommand<ReengagementStatus>
{
    public required Guid RecipientId { get; init; }
}

internal sealed partial class ProcessReengagementRecipientCommandHandler(
    IApplicationDbContext context,
    IEmailService emailService,
    ICreditService creditService,
    IReengagementSettings settings,
    ILogger<ProcessReengagementRecipientCommandHandler> logger
) : ICommandHandler<ProcessReengagementRecipientCommand, ReengagementStatus>
{
    private const int MaxErrorLength = 500;

    public async Task<Result<ReengagementStatus>> Handle(ProcessReengagementRecipientCommand command, CancellationToken cancellationToken = default)
    {
        var recipient = await context.ReengagementRecipients
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == command.RecipientId, cancellationToken)
            .ConfigureAwait(false);

        if (recipient is null)
        {
            return Result.Failure<ReengagementStatus>(ReengagementErrors.RecipientNotFound);
        }

        // Only queued recipients are processed; anything else is final
        if (recipient.Status != ReengagementStatus.Queued)
        {
            return recipient.Status;
        }

        var now = DateTimeOffset.UtcNow;
        recipient.Attempts++;
        recipient.LastAttemptOnUtc = now;

        var user = recipient.User;
        if (user is null || user.IsEmailVerified)
        {
            recipient.Status = ReengagementStatus.Skipped;
            recipient.LastError = user is null ? "User no longer exists." : "Already verified.";
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            LogSkipped(recipient.Id, recipient.LastError);
            return recipient.Status;
        }

        // Fresh link valid for the configured number of days, replacing any unused older links.
        // Saved together with the attempt counter, so a crash mid-send still counts as an attempt.
        var staleTokens = await context.EmailVerificationTokens
            .Where(t => t.UserId == user.Id && t.UsedOnUtc == null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        context.EmailVerificationTokens.RemoveRange(staleTokens);

        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        context.EmailVerificationTokens.Add(new EmailVerificationToken
        {
            UserId = user.Id,
            TokenHash = ForgotPasswordCommandHandler.HashToken(rawToken),
            ExpiresOnUtc = now.AddDays(settings.TokenValidityDays)
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var emailResult = await emailService.SendReengagementEmailAsync(
                user.Email,
                user.FirstName,
                rawToken,
                settings.TokenValidityDays,
                user.LanguagePreference,
                cancellationToken)
            .ConfigureAwait(false);

        if (emailResult.IsFailure)
        {
            recipient.LastError = Truncate(emailResult.ApplicationError.Message);
            if (recipient.Attempts >= settings.MaxAttempts)
            {
                recipient.Status = ReengagementStatus.Failed;
                recipient.FailedOnUtc = now;
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            LogSendFailed(recipient.Id, recipient.Attempts, recipient.LastError);
            return recipient.Status;
        }

        // Mark as sent BEFORE crediting: a crash between the two can at worst lose the bonus
        // (visible on the status page), never send the email or grant the credit twice.
        recipient.Status = ReengagementStatus.Sent;
        recipient.SentOnUtc = now;
        recipient.LastError = null;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await GrantBonusCreditAsync(recipient, cancellationToken).ConfigureAwait(false);

        LogSent(recipient.Id, user.Id);
        return recipient.Status;
    }

    private async Task GrantBonusCreditAsync(ReengagementRecipient recipient, CancellationToken cancellationToken)
    {
        if (recipient.BonusCreditGrantedOnUtc is not null)
        {
            return;
        }

        // Second guard besides the recipient flag; the filtered unique index on Credits is the third.
        var alreadyGranted = await context.Credits
            .AnyAsync(c => c.UserId == recipient.UserId && c.Source == CreditSources.ReengagementBonus, cancellationToken)
            .ConfigureAwait(false);

        if (!alreadyGranted)
        {
            var grant = await creditService
                .GrantCreditAsync(recipient.UserId, CreditSources.ReengagementBonus, externalReference: $"reengagement:{recipient.Id}", ct: cancellationToken)
                .ConfigureAwait(false);

            if (grant.IsFailure)
            {
                LogBonusFailed(recipient.UserId, grant.ApplicationError.Message);
                return;
            }
        }

        recipient.BonusCreditGrantedOnUtc = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string Truncate(string value) =>
        value.Length <= MaxErrorLength ? value : value[..MaxErrorLength];

    [LoggerMessage(Level = LogLevel.Information, Message = "Re-engagement email sent for recipient {RecipientId} (user {UserId})")]
    private partial void LogSent(Guid recipientId, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Re-engagement email failed for recipient {RecipientId} (attempt {Attempt}): {Error}")]
    private partial void LogSendFailed(Guid recipientId, int attempt, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "Re-engagement recipient {RecipientId} skipped: {Reason}")]
    private partial void LogSkipped(Guid recipientId, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to grant re-engagement bonus credit to user {UserId}: {Error}")]
    private partial void LogBonusFailed(Guid userId, string error);
}
