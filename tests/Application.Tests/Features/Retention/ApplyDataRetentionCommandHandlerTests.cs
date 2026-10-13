using Application.Features.Retention.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using Xunit;

namespace Application.Tests.Features.Retention;

public sealed class ApplyDataRetentionCommandHandlerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 10, 13, 3, 30, 0, TimeSpan.Zero);

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ApplyDataRetentionCommandHandler _handler;

    public ApplyDataRetentionCommandHandlerTests()
    {
        _handler = new ApplyDataRetentionCommandHandler(_context, NullLogger<ApplyDataRetentionCommandHandler>.Instance);
    }

    public void Dispose() => _context.Dispose();

    private static ApplyDataRetentionCommand Command() => new()
    {
        Now = Now,
        UnverifiedAccountRetention = TimeSpan.FromDays(90),
        ReengagementProtection = TimeSpan.FromDays(90),
        ContactMessageRetention = TimeSpan.FromDays(365),
        TokenRetention = TimeSpan.FromDays(30),
        IpAddressRetention = TimeSpan.FromDays(30),
        ReportRetention = TimeSpan.FromDays(365)
    };

    private User AddUser(
        int ageDays,
        bool verified = false,
        string? googleSubject = null,
        UserRole role = UserRole.User)
    {
        var user = new User
        {
            Email = $"{Guid.NewGuid():N}@example.com",
            PasswordHash = "hash",
            FirstName = "Test",
            LastName = "User",
            Role = role,
            CreatedOnUtc = Now.AddDays(-ageDays),
            EmailVerifiedOnUtc = verified ? Now.AddDays(-ageDays + 1) : null,
            GoogleSubject = googleSubject
        };
        _context.Users.Add(user);
        return user;
    }

    private void AddRecipient(User user, ReengagementStatus status, DateTimeOffset? sentOn = null, DateTimeOffset? failedOn = null)
    {
        _context.ReengagementRecipients.Add(new ReengagementRecipient
        {
            UserId = user.Id,
            Status = status,
            QueuedOnUtc = Now.AddDays(-200),
            SentOnUtc = sentOn,
            FailedOnUtc = failedOn
        });
    }

    private async Task<HashSet<Guid>> RemainingUserIdsAsync() =>
        (await _context.Users.Select(u => u.Id).ToListAsync().ConfigureAwait(false)).ToHashSet();

    [Fact]
    public async Task Deletes_only_unverified_accounts_older_than_the_retention_period()
    {
        var expired = AddUser(ageDays: 91);
        var young = AddUser(ageDays: 89);
        var verified = AddUser(ageDays: 400, verified: true);
        await _context.SaveChangesAsync();

        var result = await _handler.Handle(Command());

        result.IsSuccess.Should().BeTrue();
        result.Value.UnverifiedAccountsDeleted.Should().Be(1);
        var remaining = await RemainingUserIdsAsync();
        remaining.Should().NotContain(expired.Id);
        remaining.Should().Contain([young.Id, verified.Id]);
    }

    [Fact]
    public async Task Never_deletes_admins_or_google_linked_accounts()
    {
        var admin = AddUser(ageDays: 400, role: UserRole.Admin);
        var google = AddUser(ageDays: 400, googleSubject: "google-sub-1");
        await _context.SaveChangesAsync();

        var result = await _handler.Handle(Command());

        result.Value.UnverifiedAccountsDeleted.Should().Be(0);
        (await RemainingUserIdsAsync()).Should().Contain([admin.Id, google.Id]);
    }

    [Fact]
    public async Task Protects_users_still_queued_for_the_reengagement_email()
    {
        var queued = AddUser(ageDays: 200);
        AddRecipient(queued, ReengagementStatus.Queued);
        await _context.SaveChangesAsync();

        await _handler.Handle(Command());

        (await RemainingUserIdsAsync()).Should().Contain(queued.Id);
    }

    [Fact]
    public async Task Protects_users_sent_the_reengagement_email_recently_but_not_long_ago()
    {
        var sentRecently = AddUser(ageDays: 200);
        AddRecipient(sentRecently, ReengagementStatus.Sent, sentOn: Now.AddDays(-10));
        var sentLongAgo = AddUser(ageDays: 200);
        AddRecipient(sentLongAgo, ReengagementStatus.Sent, sentOn: Now.AddDays(-91));
        await _context.SaveChangesAsync();

        await _handler.Handle(Command());

        var remaining = await RemainingUserIdsAsync();
        remaining.Should().Contain(sentRecently.Id);
        remaining.Should().NotContain(sentLongAgo.Id);
    }

    [Fact]
    public async Task Protects_recent_failures_but_not_skipped_recipients()
    {
        var failedRecently = AddUser(ageDays: 200);
        AddRecipient(failedRecently, ReengagementStatus.Failed, failedOn: Now.AddDays(-5));
        var skipped = AddUser(ageDays: 200);
        AddRecipient(skipped, ReengagementStatus.Skipped);
        await _context.SaveChangesAsync();

        await _handler.Handle(Command());

        var remaining = await RemainingUserIdsAsync();
        remaining.Should().Contain(failedRecently.Id);
        remaining.Should().NotContain(skipped.Id);
    }

    [Fact]
    public async Task Deletes_old_contact_messages_and_clears_old_ip_addresses()
    {
        var oldMessage = new ContactMessage { Email = "a@example.com", Message = "old", ClientIp = "1.2.3.4", Created = Now.AddDays(-366) };
        var monthOld = new ContactMessage { Email = "b@example.com", Message = "month", ClientIp = "5.6.7.8", Created = Now.AddDays(-31) };
        var fresh = new ContactMessage { Email = "c@example.com", Message = "fresh", ClientIp = "9.9.9.9", Created = Now.AddDays(-1) };
        _context.ContactMessages.AddRange(oldMessage, monthOld, fresh);
        await _context.SaveChangesAsync();

        var result = await _handler.Handle(Command());

        result.Value.ContactMessagesDeleted.Should().Be(1);
        result.Value.IpAddressesCleared.Should().Be(1);
        var messages = await _context.ContactMessages.ToDictionaryAsync(m => m.Message);
        messages.Should().NotContainKey("old");
        messages["month"].ClientIp.Should().BeNull();
        messages["fresh"].ClientIp.Should().Be("9.9.9.9");
    }

    [Fact]
    public async Task Deletes_stale_tokens_but_keeps_verification_tokens_of_unverified_users()
    {
        var verified = AddUser(ageDays: 400, verified: true);
        var unverified = AddUser(ageDays: 20);
        var staleExpired = Now.AddDays(-40);

        _context.EmailVerificationTokens.AddRange(
            new EmailVerificationToken { UserId = verified.Id, TokenHash = "v-used", ExpiresOnUtc = staleExpired, UsedOnUtc = Now.AddDays(-41) },
            // Unverified user's token: its creation date dates the signup for re-engagement.
            new EmailVerificationToken { UserId = unverified.Id, TokenHash = "u-expired", ExpiresOnUtc = staleExpired });
        _context.PasswordResetTokens.AddRange(
            new PasswordResetToken { UserId = verified.Id, TokenHash = "r-stale", ExpiresOnUtc = staleExpired },
            new PasswordResetToken { UserId = verified.Id, TokenHash = "r-recent", ExpiresOnUtc = Now.AddDays(-5) });
        await _context.SaveChangesAsync();

        var result = await _handler.Handle(Command());

        result.Value.EmailVerificationTokensDeleted.Should().Be(1);
        result.Value.PasswordResetTokensDeleted.Should().Be(1);
        (await _context.EmailVerificationTokens.Select(t => t.TokenHash).ToListAsync()).Should().Equal("u-expired");
        (await _context.PasswordResetTokens.Select(t => t.TokenHash).ToListAsync()).Should().Equal("r-recent");
    }

    [Fact]
    public async Task Deletes_handled_reports_after_the_retention_period_but_keeps_open_ones()
    {
        var quizId = Guid.NewGuid();
        QuizReport Report(QuizReportStatus status, int handledDaysAgo) => new()
        {
            QuizId = quizId,
            Reason = QuizReportReason.FactuallyWrong,
            Status = status,
            CreatedAt = Now.AddDays(-handledDaysAgo - 10),
            ResolvedAt = status == QuizReportStatus.Open ? null : Now.AddDays(-handledDaysAgo)
        };

        var oldResolved = Report(QuizReportStatus.Resolved, 400);
        var oldDismissed = Report(QuizReportStatus.Dismissed, 366);
        var recentResolved = Report(QuizReportStatus.Resolved, 100);
        var oldOpen = Report(QuizReportStatus.Open, 500);
        _context.QuizReports.AddRange(oldResolved, oldDismissed, recentResolved, oldOpen);
        await _context.SaveChangesAsync().ConfigureAwait(true);

        var result = await _handler.Handle(Command()).ConfigureAwait(true);

        result.Value.QuizReportsDeleted.Should().Be(2);
        var remaining = await _context.QuizReports.Select(r => r.Id).ToListAsync().ConfigureAwait(true);
        remaining.Should().BeEquivalentTo([recentResolved.Id, oldOpen.Id]);
    }
}
