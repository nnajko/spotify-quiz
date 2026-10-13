using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Features.Reengagement.Commands;
using Application.Features.Reengagement.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Reengagement;

public sealed class ReengagementTests : IDisposable
{
    private static readonly DateTimeOffset Outage = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly IEmailService _emailService = Substitute.For<IEmailService>();
    private readonly ICreditService _creditService = Substitute.For<ICreditService>();
    private readonly IReengagementSettings _settings = Substitute.For<IReengagementSettings>();

    public ReengagementTests()
    {
        _settings.BatchSize.Returns(50);
        _settings.BatchIntervalMinutes.Returns(60);
        _settings.MaxAttempts.Returns(3);
        _settings.TokenValidityDays.Returns(7);

        _emailService
            .RenderReengagementEmail(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>())
            .Returns(new EmailPreview("subject", "<p>html</p>"));
        _emailService
            .SendReengagementEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        // The real CreditService persists the credit; mimic that so the duplicate guard is exercised
        _creditService
            .GrantCreditAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var credit = new Credit
                {
                    UserId = call.ArgAt<Guid>(0),
                    Source = call.ArgAt<string>(1),
                    ExpiresAt = DateTimeOffset.UtcNow.AddYears(2)
                };
                _context.Credits.Add(credit);
                _context.SaveChanges();
                return Result.Success(credit);
            });
    }

    public void Dispose() => _context.Dispose();

    private User AddUser(string email, DateTimeOffset? signedUp, bool verified = false, UserRole role = UserRole.User)
    {
        var user = new User
        {
            Email = email,
            FirstName = "Test",
            LastName = "User",
            PasswordHash = "hash",
            Role = role,
            EmailVerifiedOnUtc = verified ? signedUp ?? Outage : null,
            CreatedOnUtc = signedUp ?? DateTimeOffset.UtcNow
        };
        _context.Users.Add(user);
        if (signedUp is not null)
        {
            _context.EmailVerificationTokens.Add(new EmailVerificationToken
            {
                UserId = user.Id,
                TokenHash = Guid.NewGuid().ToString("N"),
                ExpiresOnUtc = signedUp.Value.AddHours(24),
                CreatedOnUtc = signedUp.Value
            });
        }

        _context.SaveChanges();
        return user;
    }

    private GetReengagementPreviewQueryHandler PreviewHandler() => new(_context, _emailService, _settings);

    private QueueReengagementCommandHandler QueueHandler() =>
        new(_context, NullLogger<QueueReengagementCommandHandler>.Instance);

    private ProcessReengagementRecipientCommandHandler ProcessHandler() =>
        new(_context, _emailService, _creditService, _settings, NullLogger<ProcessReengagementRecipientCommandHandler>.Instance);

    [Fact]
    public async Task Preview_DefaultsToLastVerification_AndOnlyCountsStuckUsersAfterIt()
    {
        AddUser("last-verified@example.com", Outage, verified: true);
        AddUser("before@example.com", Outage.AddDays(-10));
        AddUser("stuck1@example.com", Outage.AddDays(5));
        AddUser("stuck2@example.com", Outage.AddDays(20));
        AddUser("admin@example.com", Outage.AddDays(6), role: UserRole.Admin);
        AddUser("no-token@example.com", signedUp: null);

        var result = await PreviewHandler().Handle(new GetReengagementPreviewQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.DefaultSince.Should().Be(Outage);
        result.Value.Count.Should().Be(2);
        result.Value.Sample.Select(s => s.Email).Should().BeEquivalentTo("stuck1@example.com", "stuck2@example.com");
        result.Value.ExcludedWithoutSignupDate.Should().Be(1);
    }

    [Fact]
    public async Task Queue_IsIdempotent_AcrossRuns()
    {
        AddUser("stuck@example.com", Outage.AddDays(1));

        var first = await QueueHandler().Handle(new QueueReengagementCommand { Since = Outage });
        var second = await QueueHandler().Handle(new QueueReengagementCommand { Since = Outage });

        first.Value.Queued.Should().Be(1);
        second.IsFailure.Should().BeTrue();
        second.ApplicationError.Should().Be(ReengagementErrors.NothingToQueue);
        _context.ReengagementRecipients.Count().Should().Be(1);
    }

    [Fact]
    public async Task Process_SendsFreshSevenDayLink_AndGrantsBonusExactlyOnce()
    {
        var user = AddUser("stuck@example.com", Outage.AddDays(1));
        await QueueHandler().Handle(new QueueReengagementCommand { Since = Outage });
        var recipientId = _context.ReengagementRecipients.Single().Id;

        var result = await ProcessHandler().Handle(new ProcessReengagementRecipientCommand { RecipientId = recipientId });
        // A second run (e.g. after a restart) must not email or credit again
        var again = await ProcessHandler().Handle(new ProcessReengagementRecipientCommand { RecipientId = recipientId });

        result.Value.Should().Be(ReengagementStatus.Sent);
        again.Value.Should().Be(ReengagementStatus.Sent);
        await _emailService.Received(1).SendReengagementEmailAsync(
            user.Email, user.FirstName, Arg.Any<string>(), 7, "sv", Arg.Any<CancellationToken>());
        _context.Credits.Count(c => c.UserId == user.Id && c.Source == CreditSources.ReengagementBonus).Should().Be(1);

        var token = _context.EmailVerificationTokens.Single(t => t.UserId == user.Id);
        token.ExpiresOnUtc.Should().BeCloseTo(DateTimeOffset.UtcNow.AddDays(7), TimeSpan.FromMinutes(1));
        _context.ReengagementRecipients.Single().BonusCreditGrantedOnUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Process_DoesNotGrantBonus_WhenUserAlreadyHasOne()
    {
        var user = AddUser("stuck@example.com", Outage.AddDays(1));
        _context.Credits.Add(new Credit
        {
            UserId = user.Id,
            Source = CreditSources.ReengagementBonus,
            ExpiresAt = DateTimeOffset.UtcNow.AddYears(1)
        });
        await _context.SaveChangesAsync();
        await QueueHandler().Handle(new QueueReengagementCommand { Since = Outage });

        await ProcessHandler().Handle(new ProcessReengagementRecipientCommand { RecipientId = _context.ReengagementRecipients.Single().Id });

        await _creditService.DidNotReceiveWithAnyArgs().GrantCreditAsync(default, default!, default, default);
        _context.Credits.Count(c => c.UserId == user.Id).Should().Be(1);
    }

    [Fact]
    public async Task Process_RetriesFailures_ThenMarksFailed_WithoutCredit()
    {
        AddUser("stuck@example.com", Outage.AddDays(1));
        _emailService
            .SendReengagementEmailAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(ContactErrors.EmailSendFailed));
        await QueueHandler().Handle(new QueueReengagementCommand { Since = Outage });
        var id = _context.ReengagementRecipients.Single().Id;

        var first = await ProcessHandler().Handle(new ProcessReengagementRecipientCommand { RecipientId = id });
        await ProcessHandler().Handle(new ProcessReengagementRecipientCommand { RecipientId = id });
        var third = await ProcessHandler().Handle(new ProcessReengagementRecipientCommand { RecipientId = id });

        first.Value.Should().Be(ReengagementStatus.Queued);
        third.Value.Should().Be(ReengagementStatus.Failed);
        _context.ReengagementRecipients.Single().Attempts.Should().Be(3);
        await _creditService.DidNotReceiveWithAnyArgs().GrantCreditAsync(default, default!, default, default);
    }

    [Fact]
    public async Task Process_SkipsUsersWhoVerifiedInTheMeantime()
    {
        var user = AddUser("stuck@example.com", Outage.AddDays(1));
        await QueueHandler().Handle(new QueueReengagementCommand { Since = Outage });
        user.EmailVerifiedOnUtc = DateTimeOffset.UtcNow;
        await _context.SaveChangesAsync();

        var result = await ProcessHandler().Handle(new ProcessReengagementRecipientCommand { RecipientId = _context.ReengagementRecipients.Single().Id });

        result.Value.Should().Be(ReengagementStatus.Skipped);
        await _emailService.DidNotReceiveWithAnyArgs()
            .SendReengagementEmailAsync(default!, default!, default!, default, default!, default);
    }
}
