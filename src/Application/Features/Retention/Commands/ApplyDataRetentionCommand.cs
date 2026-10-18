using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Party;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Application.Features.Retention.Commands;

/// <summary>
/// Deletes or anonymizes personal data that has outlived the retention periods stated in the
/// privacy policy. Run daily by a background job.
/// </summary>
public sealed record ApplyDataRetentionCommand : ICommand<DataRetentionResult>
{
    /// <summary>
    /// The reference time. Passed in (rather than read from the clock) so the rules are testable.
    /// </summary>
    public required DateTimeOffset Now { get; init; }

    /// <summary>
    /// Accounts that were never verified are deleted this long after they were created.
    /// </summary>
    public required TimeSpan UnverifiedAccountRetention { get; init; }

    /// <summary>
    /// An unverified user who was sent (or is still due) the re-engagement email is kept for at
    /// least this long after the email, so the 7-day link and the bonus credit stay usable.
    /// </summary>
    public required TimeSpan ReengagementProtection { get; init; }

    /// <summary>
    /// Contact form messages are deleted this long after they were received.
    /// </summary>
    public required TimeSpan ContactMessageRetention { get; init; }

    /// <summary>
    /// Used or expired email-verification and password-reset tokens are deleted this long after
    /// they stopped being usable.
    /// </summary>
    public required TimeSpan TokenRetention { get; init; }

    /// <summary>
    /// Stored client IP addresses are cleared this long after they were recorded.
    /// </summary>
    public required TimeSpan IpAddressRetention { get; init; }

    /// <summary>
    /// Resolved or dismissed quiz reports are deleted this long after they were handled.
    /// </summary>
    public required TimeSpan ReportRetention { get; init; }

    /// <summary>
    /// Party games (private party-only quizzes) are deleted this long after they were created.
    /// </summary>
    public TimeSpan PartyRetention { get; init; } = TimeSpan.FromDays(30);

    /// <summary>
    /// Clip playback failure counts (anonymous, per song and day) are deleted this long after the day.
    /// </summary>
    public TimeSpan PlaybackFailureRetention { get; init; } = TimeSpan.FromDays(90);
}

public sealed record DataRetentionResult
{
    public int UnverifiedAccountsDeleted { get; init; }
    public int ContactMessagesDeleted { get; init; }
    public int EmailVerificationTokensDeleted { get; init; }
    public int PasswordResetTokensDeleted { get; init; }
    public int IpAddressesCleared { get; init; }
    public int QuizReportsDeleted { get; init; }
    public int PartiesDeleted { get; init; }
    public int PlaybackFailuresDeleted { get; init; }
}

internal sealed partial class ApplyDataRetentionCommandHandler(
    IApplicationDbContext context,
    ILogger<ApplyDataRetentionCommandHandler> logger
) : ICommandHandler<ApplyDataRetentionCommand, DataRetentionResult>
{
    public async Task<Result<DataRetentionResult>> Handle(
        ApplyDataRetentionCommand command,
        CancellationToken cancellationToken = default)
    {
        // Each category is saved separately so one failing category doesn't block the others
        // on the next run, and the counts in the log match what was committed.
        var accounts = await DeleteUnverifiedAccountsAsync(command, cancellationToken).ConfigureAwait(false);
        var messages = await DeleteOldContactMessagesAsync(command, cancellationToken).ConfigureAwait(false);
        var (verificationTokens, resetTokens) = await DeleteStaleTokensAsync(command, cancellationToken).ConfigureAwait(false);
        var ips = await ClearOldIpAddressesAsync(command, cancellationToken).ConfigureAwait(false);
        var reports = await DeleteHandledReportsAsync(command, cancellationToken).ConfigureAwait(false);
        var createdBefore = command.Now - command.PartyRetention;
        var parties = await PartyQuizCleanup
            .DeleteAsync(context, context.Quizzes.Where(q => q.Created < createdBefore), cancellationToken)
            .ConfigureAwait(false);

        var playbackFailures = await DeleteOldPlaybackFailuresAsync(command, cancellationToken).ConfigureAwait(false);

        var result = new DataRetentionResult
        {
            PlaybackFailuresDeleted = playbackFailures,
            UnverifiedAccountsDeleted = accounts,
            ContactMessagesDeleted = messages,
            EmailVerificationTokensDeleted = verificationTokens,
            PasswordResetTokensDeleted = resetTokens,
            IpAddressesCleared = ips,
            QuizReportsDeleted = reports,
            PartiesDeleted = parties
        };

        LogRetentionApplied(accounts, messages, verificationTokens, resetTokens, ips, reports, parties);

        return result;
    }

    private async Task<int> DeleteOldPlaybackFailuresAsync(ApplyDataRetentionCommand command, CancellationToken cancellationToken)
    {
        var before = DateOnly.FromDateTime((command.Now - command.PlaybackFailureRetention).UtcDateTime);
        var rows = await context.SongPlaybackFailures
            .Where(f => f.Day < before)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return 0;
        }

        context.SongPlaybackFailures.RemoveRange(rows);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return rows.Count;
    }

    /// <summary>
    /// Users that are eligible for deletion: never verified (by email or Google), not admins,
    /// older than the retention period, and not protected by the re-engagement campaign.
    /// </summary>
    internal static IQueryable<User> ExpiredUnverifiedUsers(IApplicationDbContext context, ApplyDataRetentionCommand command)
    {
        var createdBefore = command.Now - command.UnverifiedAccountRetention;
        var protectedAfter = command.Now - command.ReengagementProtection;

        return context.Users
            .Where(u => u.EmailVerifiedOnUtc == null
                        && u.GoogleSubject == null
                        && u.Role != UserRole.Admin
                        && u.CreatedOnUtc < createdBefore)
            // Protected: still queued (not yet sent), sent recently, or failed recently (the
            // campaign may be re-run for them). Skipped recipients are not protected.
            .Where(u => !context.ReengagementRecipients.Any(r =>
                r.UserId == u.Id
                && (r.Status == ReengagementStatus.Queued
                    || (r.SentOnUtc != null && r.SentOnUtc > protectedAfter)
                    || (r.Status == ReengagementStatus.Failed
                        && (r.FailedOnUtc == null || r.FailedOnUtc > protectedAfter)))));
    }

    private async Task<int> DeleteUnverifiedAccountsAsync(ApplyDataRetentionCommand command, CancellationToken cancellationToken)
    {
        var users = await ExpiredUnverifiedUsers(context, command)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (users.Count == 0)
        {
            return 0;
        }

        var userIds = users.Select(u => u.Id).ToList();

        // Mirrors DeleteUserCommand: refresh tokens are removed explicitly, everything else that
        // belongs to the user (tokens, credits, re-engagement rows, ...) cascades in the database.
        var refreshTokens = await context.RefreshTokens
            .Where(t => userIds.Contains(t.UserId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        context.RefreshTokens.RemoveRange(refreshTokens);
        context.Users.RemoveRange(users);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return users.Count;
    }

    private async Task<int> DeleteOldContactMessagesAsync(ApplyDataRetentionCommand command, CancellationToken cancellationToken)
    {
        var receivedBefore = command.Now - command.ContactMessageRetention;

        var messages = await context.ContactMessages
            .Where(m => m.Created < receivedBefore)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (messages.Count == 0)
        {
            return 0;
        }

        context.ContactMessages.RemoveRange(messages);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return messages.Count;
    }

    private async Task<(int VerificationTokens, int ResetTokens)> DeleteStaleTokensAsync(
        ApplyDataRetentionCommand command,
        CancellationToken cancellationToken)
    {
        var staleBefore = command.Now - command.TokenRetention;

        // Verification tokens of still-unverified users are kept: their creation time is how the
        // re-engagement feature dates a signup, and they disappear with the account anyway.
        var verificationTokens = await context.EmailVerificationTokens
            .Where(t => (t.UsedOnUtc != null ? t.UsedOnUtc < staleBefore : t.ExpiresOnUtc < staleBefore)
                        && context.Users.Any(u => u.Id == t.UserId && u.EmailVerifiedOnUtc != null))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var resetTokens = await context.PasswordResetTokens
            .Where(t => t.UsedOnUtc != null ? t.UsedOnUtc < staleBefore : t.ExpiresOnUtc < staleBefore)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (verificationTokens.Count == 0 && resetTokens.Count == 0)
        {
            return (0, 0);
        }

        context.EmailVerificationTokens.RemoveRange(verificationTokens);
        context.PasswordResetTokens.RemoveRange(resetTokens);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return (verificationTokens.Count, resetTokens.Count);
    }

    private async Task<int> ClearOldIpAddressesAsync(ApplyDataRetentionCommand command, CancellationToken cancellationToken)
    {
        var recordedBefore = command.Now - command.IpAddressRetention;

        var messages = await context.ContactMessages
            .Where(m => m.ClientIp != null && m.Created < recordedBefore)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (messages.Count == 0)
        {
            return 0;
        }

        foreach (var message in messages)
        {
            message.ClientIp = null;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return messages.Count;
    }

    private async Task<int> DeleteHandledReportsAsync(ApplyDataRetentionCommand command, CancellationToken cancellationToken)
    {
        var handledBefore = command.Now - command.ReportRetention;

        var reports = await context.QuizReports
            .Where(r => r.Status != QuizReportStatus.Open && r.ResolvedAt != null && r.ResolvedAt < handledBefore)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (reports.Count == 0)
        {
            return 0;
        }

        context.QuizReports.RemoveRange(reports);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return reports.Count;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Data retention applied: {Accounts} unverified accounts deleted, {Messages} contact messages deleted, " +
                  "{VerificationTokens} verification tokens and {ResetTokens} reset tokens deleted, {Ips} IP addresses cleared, " +
                  "{Reports} handled quiz reports deleted, {Parties} old parties deleted")]
    private partial void LogRetentionApplied(int accounts, int messages, int verificationTokens, int resetTokens, int ips, int reports, int parties);
}
