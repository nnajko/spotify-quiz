using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using FluentValidation;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Mailings;

/// <summary>Creates a draft (no <see cref="Id"/>) or updates one. Only drafts can be edited.</summary>
public sealed record SaveMailingCommand : ICommand<Guid>
{
    public Guid? Id { get; init; }
    public required string Name { get; init; }
    public required string Subject { get; init; }
    public string Preheader { get; init; } = string.Empty;
    public required string Body { get; init; }
    public MailingAudience Audience { get; init; } = MailingAudience.AllVerified;
    public bool GrantBonusCredit { get; init; }
}

internal sealed class SaveMailingCommandValidator : AbstractValidator<SaveMailingCommand>
{
    public SaveMailingCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Mailing.MaxNameLength);
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(Mailing.MaxSubjectLength);
        RuleFor(x => x.Preheader).MaximumLength(Mailing.MaxPreheaderLength);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(Mailing.MaxBodyLength);
        RuleFor(x => x.Audience).IsInEnum();
    }
}

public sealed record DeleteMailingCommand(Guid Id) : ICommand;

/// <summary>Sends the saved mailing to the signed-in admin only. No bonus credit.</summary>
public sealed record SendMailingTestCommand(Guid Id) : ICommand;

/// <summary>Fixes the recipients and starts sending in the background.</summary>
public sealed record StartMailingCommand(Guid Id) : ICommand<int>;

public enum MailingStateAction
{
    Pause,
    Resume,
    Cancel
}

public sealed record ChangeMailingStateCommand(Guid Id, MailingStateAction Action) : ICommand;

/// <summary>Puts failed recipients back in the queue (and the mailing back to sending).</summary>
public sealed record RetryFailedMailingRecipientsCommand(Guid Id) : ICommand<int>;

internal sealed class SaveMailingCommandHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : ICommandHandler<SaveMailingCommand, Guid>
{
    public async Task<Result<Guid>> Handle(SaveMailingCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin || currentUser.UserId is not { } adminId)
        {
            return Result.Failure<Guid>(UserErrors.NotAuthorized);
        }

        Mailing mailing;
        if (command.Id is { } id)
        {
            var existing = await context.Mailings.FirstOrDefaultAsync(m => m.Id == id, cancellationToken).ConfigureAwait(false);
            if (existing is null)
            {
                return Result.Failure<Guid>(MailingErrors.NotFound);
            }

            if (existing.Status != MailingStatus.Draft)
            {
                return Result.Failure<Guid>(MailingErrors.NotDraft);
            }

            mailing = existing;
            mailing.Name = command.Name.Trim();
            mailing.Subject = command.Subject.Trim();
            mailing.Body = command.Body;
        }
        else
        {
            mailing = new Mailing
            {
                Name = command.Name.Trim(),
                Subject = command.Subject.Trim(),
                Body = command.Body,
                CreatedByUserId = adminId
            };
            context.Mailings.Add(mailing);
        }

        mailing.Preheader = command.Preheader.Trim();
        mailing.Audience = command.Audience;
        mailing.GrantBonusCredit = command.GrantBonusCredit;
        mailing.UpdatedOnUtc = DateTimeOffset.UtcNow;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return mailing.Id;
    }
}

internal sealed class DeleteMailingCommandHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : ICommandHandler<DeleteMailingCommand>
{
    public async Task<Result> Handle(DeleteMailingCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure(UserErrors.NotAuthorized);
        }

        var mailing = await context.Mailings.FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (mailing is null)
        {
            return Result.Failure(MailingErrors.NotFound);
        }

        if (mailing.Status != MailingStatus.Draft)
        {
            return Result.Failure(MailingErrors.NotDraft);
        }

        context.Mailings.Remove(mailing);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}

internal sealed class SendMailingTestCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    MailingComposer composer,
    IEmailService emailService
) : ICommandHandler<SendMailingTestCommand>
{
    public async Task<Result> Handle(SendMailingTestCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin || currentUser.UserId is not { } adminId)
        {
            return Result.Failure(UserErrors.NotAuthorized);
        }

        var mailing = await context.Mailings.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (mailing is null)
        {
            return Result.Failure(MailingErrors.NotFound);
        }

        var admin = await context.Users.AsNoTracking()
            .Where(u => u.Id == adminId)
            .Select(u => new { u.Email, u.FirstName })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (admin is null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        var email = composer.Compose(mailing, adminId, admin.FirstName, DateTimeOffset.UtcNow);
        var test = email with { Subject = $"[Test] {email.Subject}" };
        var result = await emailService.SendMailingEmailAsync(admin.Email, test, composer.Unsubscribe(adminId), cancellationToken)
            .ConfigureAwait(false);
        return result.IsFailure ? Result.Failure(MailingErrors.TestSendFailed) : Result.Success();
    }
}

internal sealed partial class StartMailingCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ILogger<StartMailingCommandHandler> logger
) : ICommandHandler<StartMailingCommand, int>
{
    public async Task<Result<int>> Handle(StartMailingCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin || currentUser.UserId is not { } adminId)
        {
            return Result.Failure<int>(UserErrors.NotAuthorized);
        }

        var mailing = await context.Mailings.FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (mailing is null)
        {
            return Result.Failure<int>(MailingErrors.NotFound);
        }

        if (mailing.Status != MailingStatus.Draft)
        {
            return Result.Failure<int>(MailingErrors.NotDraft);
        }

        // Recipients are fixed now: people who sign up later aren't included
        var users = await MailingAudiences.Users(context, mailing.Audience, adminId)
            .Select(u => new { u.Id, u.Email })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (users.Count == 0)
        {
            return Result.Failure<int>(MailingErrors.NoRecipients);
        }

        foreach (var user in users)
        {
            context.MailingRecipients.Add(new MailingRecipient { MailingId = mailing.Id, UserId = user.Id, Email = user.Email });
        }

        var now = DateTimeOffset.UtcNow;
        mailing.Status = MailingStatus.Sending;
        mailing.StartedByUserId = adminId;
        mailing.StartedOnUtc = now;
        mailing.UpdatedOnUtc = now;
        mailing.RecipientCount = users.Count;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogStarted(mailing.Id, mailing.Name, adminId, users.Count, mailing.Audience, mailing.GrantBonusCredit);
        return users.Count;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Mailing {MailingId} ({Name}) started by {AdminUserId}: {Count} recipients, audience {Audience}, bonus {Bonus}")]
    private partial void LogStarted(Guid mailingId, string name, Guid adminUserId, int count, MailingAudience audience, bool bonus);
}

internal sealed partial class ChangeMailingStateCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ILogger<ChangeMailingStateCommandHandler> logger
) : ICommandHandler<ChangeMailingStateCommand>
{
    public async Task<Result> Handle(ChangeMailingStateCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin || currentUser.UserId is not { } adminId)
        {
            return Result.Failure(UserErrors.NotAuthorized);
        }

        var mailing = await context.Mailings.FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (mailing is null)
        {
            return Result.Failure(MailingErrors.NotFound);
        }

        var now = DateTimeOffset.UtcNow;
        switch (command.Action)
        {
            case MailingStateAction.Pause when mailing.Status == MailingStatus.Sending:
                mailing.Status = MailingStatus.Paused;
                break;
            case MailingStateAction.Resume when mailing.Status == MailingStatus.Paused:
                mailing.Status = MailingStatus.Sending;
                break;
            case MailingStateAction.Cancel when mailing.Status is MailingStatus.Sending or MailingStatus.Paused:
                mailing.Status = MailingStatus.Cancelled;
                mailing.CancelledOnUtc = now;
                var pending = await context.MailingRecipients
                    .Where(r => r.MailingId == mailing.Id && r.Status == MailingRecipientStatus.Pending && r.AttemptStartedOnUtc == null)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);
                foreach (var recipient in pending)
                {
                    recipient.Status = MailingRecipientStatus.Skipped;
                    recipient.Error = "Utskicket avbröts.";
                }

                break;
            default:
                return Result.Failure(MailingErrors.InvalidState);
        }

        mailing.UpdatedOnUtc = now;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        LogStateChanged(mailing.Id, command.Action, adminId);
        return Result.Success();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Mailing {MailingId}: {Action} by {AdminUserId}")]
    private partial void LogStateChanged(Guid mailingId, MailingStateAction action, Guid adminUserId);
}

internal sealed class RetryFailedMailingRecipientsCommandHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : ICommandHandler<RetryFailedMailingRecipientsCommand, int>
{
    public async Task<Result<int>> Handle(RetryFailedMailingRecipientsCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<int>(UserErrors.NotAuthorized);
        }

        var mailing = await context.Mailings.FirstOrDefaultAsync(m => m.Id == command.Id, cancellationToken).ConfigureAwait(false);
        if (mailing is null)
        {
            return Result.Failure<int>(MailingErrors.NotFound);
        }

        if (mailing.Status is MailingStatus.Draft or MailingStatus.Cancelled)
        {
            return Result.Failure<int>(MailingErrors.InvalidState);
        }

        var failed = await context.MailingRecipients
            .Where(r => r.MailingId == mailing.Id && r.Status == MailingRecipientStatus.Failed)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var recipient in failed)
        {
            recipient.Status = MailingRecipientStatus.Pending;
            recipient.AttemptStartedOnUtc = null;
            recipient.Error = null;
        }

        if (failed.Count > 0 && mailing.Status == MailingStatus.Completed)
        {
            mailing.Status = MailingStatus.Sending;
            mailing.CompletedOnUtc = null;
        }

        mailing.UpdatedOnUtc = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return failed.Count;
    }
}
