using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Mailings;

/// <summary>
/// Picks the next recipients to send to (run by the background job every minute): the oldest
/// sending mailing, at most <c>PerMinute</c>, never beyond the rolling 24-hour limit. Also
/// recovers recipients left mid-send by a crash and completes finished mailings.
/// </summary>
public sealed record SelectMailingBatchCommand : ICommand<IReadOnlyList<Guid>>
{
    /// <summary>Overridable for tests.</summary>
    public DateTimeOffset? Now { get; init; }
}

/// <summary>Sends one recipient their email, then grants the bonus credit if the mailing has one.</summary>
public sealed record ProcessMailingRecipientCommand(Guid RecipientId) : ICommand<MailingRecipientStatus>;

internal sealed partial class SelectMailingBatchCommandHandler(
    IApplicationDbContext context,
    IMailingSettings settings,
    ILogger<SelectMailingBatchCommandHandler> logger
) : ICommandHandler<SelectMailingBatchCommand, IReadOnlyList<Guid>>
{
    /// <summary>A send that hasn't finished after this long was interrupted (crash/restart).</summary>
    internal static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(10);

    public async Task<Result<IReadOnlyList<Guid>>> Handle(SelectMailingBatchCommand command, CancellationToken cancellationToken = default)
    {
        var now = command.Now ?? DateTimeOffset.UtcNow;

        var mailing = await context.Mailings
            .Where(m => m.Status == MailingStatus.Sending)
            .OrderBy(m => m.StartedOnUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (mailing is null)
        {
            return Array.Empty<Guid>();
        }

        // A recipient whose send started but never finished may already have the email, so it is
        // marked failed (an admin can retry) instead of being sent again automatically.
        var stuckBefore = now - StuckAfter;
        var stuck = await context.MailingRecipients
            .Where(r => r.MailingId == mailing.Id && r.Status == MailingRecipientStatus.Pending &&
                        r.AttemptStartedOnUtc != null && r.AttemptStartedOnUtc < stuckBefore)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var recipient in stuck)
        {
            recipient.Status = MailingRecipientStatus.Failed;
            recipient.AttemptStartedOnUtc = null;
            recipient.Error = "Avbröts under sändningen – kan redan ha skickats.";
        }

        var open = await context.MailingRecipients
            .CountAsync(r => r.MailingId == mailing.Id && r.Status == MailingRecipientStatus.Pending, cancellationToken)
            .ConfigureAwait(false);

        if (open == 0)
        {
            mailing.Status = MailingStatus.Completed;
            mailing.CompletedOnUtc = now;
            mailing.UpdatedOnUtc = now;
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            LogCompleted(mailing.Id, mailing.Name);
            return Array.Empty<Guid>();
        }

        if (stuck.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var sentLast24Hours = await MailingCounts.SentLast24HoursAsync(context, now, cancellationToken).ConfigureAwait(false);
        var size = MailingAudiences.BatchSize(settings.PerMinute, settings.DailyLimit, sentLast24Hours);
        if (size == 0)
        {
            LogDailyLimit(mailing.Id, settings.DailyLimit);
            return Array.Empty<Guid>();
        }

        var batch = await context.MailingRecipients
            .AsNoTracking()
            .Where(r => r.MailingId == mailing.Id && r.Status == MailingRecipientStatus.Pending && r.AttemptStartedOnUtc == null)
            .OrderBy(r => r.Id)
            .Select(r => r.Id)
            .Take(size)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return batch;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Mailing {MailingId} ({Name}) completed")]
    private partial void LogCompleted(Guid mailingId, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "Mailing {MailingId} waiting: daily limit of {DailyLimit} reached")]
    private partial void LogDailyLimit(Guid mailingId, int dailyLimit);
}

internal sealed partial class ProcessMailingRecipientCommandHandler(
    IApplicationDbContext context,
    IEmailService emailService,
    ICreditService creditService,
    MailingComposer composer,
    ILogger<ProcessMailingRecipientCommandHandler> logger
) : ICommandHandler<ProcessMailingRecipientCommand, MailingRecipientStatus>
{
    public async Task<Result<MailingRecipientStatus>> Handle(ProcessMailingRecipientCommand command, CancellationToken cancellationToken = default)
    {
        var recipient = await context.MailingRecipients
            .Include(r => r.Mailing)
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == command.RecipientId, cancellationToken)
            .ConfigureAwait(false);

        if (recipient?.Mailing is not { } mailing)
        {
            return Result.Failure<MailingRecipientStatus>(MailingErrors.NotFound);
        }

        // Only pending recipients of a sending mailing, and never one with a send in progress:
        // that's what makes a restart or a duplicate job run unable to send twice.
        if (mailing.Status != MailingStatus.Sending ||
            recipient.Status != MailingRecipientStatus.Pending ||
            recipient.AttemptStartedOnUtc is not null)
        {
            return recipient.Status;
        }

        var now = DateTimeOffset.UtcNow;
        var user = recipient.User;
        var isTest = mailing.Audience == MailingAudience.TestOnly;
        var skipReason = user is null ? "Kontot finns inte längre."
            : !isTest && !user.NewsEmails ? "Har avregistrerat sig från nyheter."
            : !isTest && user.EmailVerifiedOnUtc is null ? "E-postadressen är inte verifierad."
            : null;

        if (skipReason is not null)
        {
            recipient.Status = MailingRecipientStatus.Skipped;
            recipient.Error = skipReason;
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return recipient.Status;
        }

        recipient.Attempts++;
        recipient.AttemptStartedOnUtc = now;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var email = composer.Compose(mailing, user!.Id, user.FirstName, mailing.StartedOnUtc ?? now);
        var result = await emailService
            .SendMailingEmailAsync(user.Email, email, composer.Unsubscribe(user.Id), cancellationToken)
            .ConfigureAwait(false);

        recipient.AttemptStartedOnUtc = null;
        if (result.IsFailure)
        {
            recipient.Status = MailingRecipientStatus.Failed;
            recipient.Error = Truncate(result.ApplicationError.Message);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            LogFailed(recipient.Id, recipient.Error);
            return recipient.Status;
        }

        // Marked sent before crediting: a crash in between can at worst lose the bonus (visible
        // in the counts), never send the email or grant the credit twice.
        recipient.Status = MailingRecipientStatus.Sent;
        recipient.SentOnUtc = now;
        recipient.Error = null;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (mailing.GrantBonusCredit && !isTest)
        {
            await GrantBonusAsync(recipient, mailing, cancellationToken).ConfigureAwait(false);
        }

        return recipient.Status;
    }

    private async Task GrantBonusAsync(MailingRecipient recipient, Mailing mailing, CancellationToken cancellationToken)
    {
        if (recipient.BonusGrantedOnUtc is not null)
        {
            return;
        }

        var reference = CreditSources.MailingBonusReference(mailing.Id);

        // Second guard besides the recipient flag; the filtered unique index on Credits is the third
        var alreadyGranted = await context.Credits
            .AnyAsync(c => c.UserId == recipient.UserId && c.Source == CreditSources.MailingBonus && c.ExternalReference == reference, cancellationToken)
            .ConfigureAwait(false);

        if (!alreadyGranted)
        {
            var grant = await creditService
                .GrantCreditAsync(recipient.UserId, CreditSources.MailingBonus, reference, cancellationToken)
                .ConfigureAwait(false);
            if (grant.IsFailure)
            {
                LogBonusFailed(recipient.UserId, mailing.Id, grant.ApplicationError.Message);
                return;
            }
        }

        recipient.BonusGrantedOnUtc = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string Truncate(string value) =>
        value.Length <= MailingRecipient.MaxErrorLength ? value : value[..MailingRecipient.MaxErrorLength];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Mailing recipient {RecipientId} failed: {Error}")]
    private partial void LogFailed(Guid recipientId, string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to grant mailing bonus credit to user {UserId} for mailing {MailingId}: {Error}")]
    private partial void LogBonusFailed(Guid userId, Guid mailingId, string error);
}

/// <summary>Reads the news subscription behind an unsubscribe link (no sign-in needed).</summary>
public sealed record GetNewsSubscriptionQuery(string? Token) : IQuery<NewsSubscriptionDto>;

/// <summary>Unsubscribes from (or re-subscribes to) news through the link in a mailing.</summary>
public sealed record SetNewsSubscriptionCommand(string? Token, bool Subscribed) : ICommand<NewsSubscriptionDto>;

internal sealed class GetNewsSubscriptionQueryHandler(IApplicationDbContext context, IMailingUnsubscribeTokens tokens)
    : IQueryHandler<GetNewsSubscriptionQuery, NewsSubscriptionDto>
{
    public async Task<Result<NewsSubscriptionDto>> Handle(GetNewsSubscriptionQuery query, CancellationToken cancellationToken = default)
    {
        if (tokens.Validate(query.Token) is not { } userId)
        {
            return Result.Failure<NewsSubscriptionDto>(MailingErrors.InvalidToken);
        }

        var user = await context.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.Email, u.NewsEmails })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return user is null
            ? Result.Failure<NewsSubscriptionDto>(MailingErrors.InvalidToken)
            : new NewsSubscriptionDto { Subscribed = user.NewsEmails, MaskedEmail = MailingAudiences.MaskEmail(user.Email) };
    }
}

internal sealed partial class SetNewsSubscriptionCommandHandler(
    IApplicationDbContext context,
    IMailingUnsubscribeTokens tokens,
    ILogger<SetNewsSubscriptionCommandHandler> logger
) : ICommandHandler<SetNewsSubscriptionCommand, NewsSubscriptionDto>
{
    public async Task<Result<NewsSubscriptionDto>> Handle(SetNewsSubscriptionCommand command, CancellationToken cancellationToken = default)
    {
        if (tokens.Validate(command.Token) is not { } userId)
        {
            return Result.Failure<NewsSubscriptionDto>(MailingErrors.InvalidToken);
        }

        var user = await context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<NewsSubscriptionDto>(MailingErrors.InvalidToken);
        }

        if (user.NewsEmails != command.Subscribed)
        {
            user.NewsEmails = command.Subscribed;
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            LogChanged(userId, command.Subscribed);
        }

        return new NewsSubscriptionDto { Subscribed = user.NewsEmails, MaskedEmail = MailingAudiences.MaskEmail(user.Email) };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "User {UserId} news emails set to {Subscribed} via unsubscribe link")]
    private partial void LogChanged(Guid userId, bool subscribed);
}
