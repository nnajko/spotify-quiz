using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Features.Mailings;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Infrastructure.Options;
using Infrastructure.Resources;
using Infrastructure.Services;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Mailings;

public sealed class MailingTests : IDisposable
{
    private static readonly Uri Site = new("https://www.quizlas.se");

    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly ICreditService _credits = Substitute.For<ICreditService>();
    private readonly IMailingSettings _settings = Substitute.For<IMailingSettings>();
    private readonly ICurrentUser _admin = Substitute.For<ICurrentUser>();
    private readonly MailingUnsubscribeTokens _tokens = new("test-secret-that-is-long-enough-for-hmac-0123456789");
    private readonly EmailService _realEmail = CreateEmailService();
    private readonly MailingComposer _composer;
    private readonly User _adminUser;

    public MailingTests()
    {
        _settings.PerMinute.Returns(30);
        _settings.DailyLimit.Returns(280);
        _settings.FrontendBaseUrl.Returns(Site);
        _settings.ApiBaseUrl.Returns(new Uri("https://api.quizlas.se"));
        _settings.BusinessName.Returns("Niklas Blomqvist / Quizlas");
        _settings.ContactEmail.Returns("me@blomqvistniklas.se");

        // Render with the real layout, never send
        _email.RenderMailingEmail(Arg.Any<MailingEmailContent>())
            .Returns(call => _realEmail.RenderMailingEmail(call.Arg<MailingEmailContent>()));
        _email.SendMailingEmailAsync(Arg.Any<string>(), Arg.Any<EmailPreview>(), Arg.Any<MailingUnsubscribe>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _credits.GrantCreditAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var credit = new Credit
                {
                    UserId = call.ArgAt<Guid>(0),
                    Source = call.ArgAt<string>(1),
                    ExternalReference = call.ArgAt<string?>(2),
                    ExpiresAt = DateTimeOffset.UtcNow.AddYears(2)
                };
                _context.Credits.Add(credit);
                _context.SaveChanges();
                return Result.Success(credit);
            });

        _composer = new MailingComposer(_email, _settings, _tokens);
        _adminUser = AddUser("admin@quizlas.se", role: UserRole.Admin);
        _admin.IsAdmin.Returns(true);
        _admin.UserId.Returns(_adminUser.Id);
    }

    public void Dispose() => _context.Dispose();

    private static EmailService CreateEmailService()
    {
        var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var options = Options.Create(new SmtpOptions
        {
            Host = "localhost",
            FromEmail = "noreply@quizlas.se",
            FromName = "Quizlas",
            ToEmail = "admin@quizlas.se",
            FrontendBaseUrl = Site
        });
        return new EmailService(options, services.GetRequiredService<IStringLocalizer<Emails>>(), NullLogger<EmailService>.Instance);
    }

    private User AddUser(string email, bool verified = true, bool news = true, UserRole role = UserRole.User, string firstName = "Anna")
    {
        var user = new User
        {
            Email = email,
            FirstName = firstName,
            LastName = "Test",
            PasswordHash = "hash",
            Role = role,
            EmailVerifiedOnUtc = verified ? DateTimeOffset.UtcNow.AddDays(-10) : null,
            NewsEmails = news
        };
        _context.Users.Add(user);
        _context.SaveChanges();
        return user;
    }

    private void AddPurchase(User user) =>
        _context.ProcessedStripeEvents.Add(new ProcessedStripeEvent
        {
            CheckoutSessionId = $"cs_{Guid.NewGuid():N}",
            EventId = $"evt_{Guid.NewGuid():N}",
            UserId = user.Id,
            CreditsGranted = 5
        });

    private Mailing AddMailing(MailingAudience audience = MailingAudience.AllVerified, bool bonus = false, string body = "# Hej {förnamn}!\n\nNytt på Quizlas.")
    {
        var mailing = new Mailing
        {
            Name = "Quizlas 2.0",
            Subject = "Nyheter för {förnamn}",
            Body = body,
            Audience = audience,
            GrantBonusCredit = bonus,
            CreatedByUserId = _adminUser.Id
        };
        _context.Mailings.Add(mailing);
        _context.SaveChanges();
        return mailing;
    }

    private Task<Result<int>> Start(Mailing mailing) =>
        new StartMailingCommandHandler(_context, _admin, NullLogger<StartMailingCommandHandler>.Instance)
            .Handle(new StartMailingCommand(mailing.Id));

    private Task<Result<IReadOnlyList<Guid>>> Select(DateTimeOffset? now = null) =>
        new SelectMailingBatchCommandHandler(_context, _settings, NullLogger<SelectMailingBatchCommandHandler>.Instance)
            .Handle(new SelectMailingBatchCommand { Now = now });

    private Task<Result<MailingRecipientStatus>> Process(Guid recipientId) =>
        new ProcessMailingRecipientCommandHandler(_context, _email, _credits, _composer, NullLogger<ProcessMailingRecipientCommandHandler>.Instance)
            .Handle(new ProcessMailingRecipientCommand(recipientId));

    private async Task SendAll()
    {
        var batch = (await Select().ConfigureAwait(false)).Value;
        foreach (var id in batch)
        {
            await Process(id).ConfigureAwait(false);
        }
    }

    // ── Audience ─────────────────────────────────────────

    [Fact]
    public async Task Start_AllVerified_IncludesVerifiedUsersOnly_AndExcludesOptOuts()
    {
        var anna = AddUser("anna@example.com");
        AddUser("unverified@example.com", verified: false);
        AddUser("optout@example.com", news: false);
        var mailing = AddMailing();

        var result = await Start(mailing);

        result.Value.Should().Be(2); // anna + the admin
        _context.MailingRecipients.Select(r => r.UserId).Should().BeEquivalentTo([anna.Id, _adminUser.Id]);
        mailing.Status.Should().Be(MailingStatus.Sending);
        mailing.StartedByUserId.Should().Be(_adminUser.Id);
        mailing.RecipientCount.Should().Be(2);
    }

    [Fact]
    public async Task Start_Paying_IncludesOnlyUsersWithAPurchase()
    {
        var buyer = AddUser("buyer@example.com");
        AddUser("free@example.com");
        var optedOutBuyer = AddUser("optout-buyer@example.com", news: false);
        AddPurchase(buyer);
        AddPurchase(optedOutBuyer);
        await _context.SaveChangesAsync();

        await Start(AddMailing(MailingAudience.Paying));

        _context.MailingRecipients.Select(r => r.UserId).Should().BeEquivalentTo([buyer.Id]);
    }

    [Fact]
    public async Task Start_TestOnly_SendsOnlyToTheAdmin()
    {
        AddUser("anna@example.com");

        await Start(AddMailing(MailingAudience.TestOnly));

        _context.MailingRecipients.Select(r => r.UserId).Should().BeEquivalentTo([_adminUser.Id]);
    }

    [Fact]
    public async Task Start_FixesRecipients_LaterSignupsAreNotIncluded()
    {
        var mailing = AddMailing();
        await Start(mailing);
        AddUser("late@example.com");

        await SendAll();

        _context.MailingRecipients.Count().Should().Be(1);
        await _email.Received(1).SendMailingEmailAsync(Arg.Any<string>(), Arg.Any<EmailPreview>(), Arg.Any<MailingUnsubscribe>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Start_CanOnlyStartADraftOnce()
    {
        var mailing = AddMailing();
        await Start(mailing);

        var again = await Start(mailing);

        again.ApplicationError.Should().Be(MailingErrors.NotDraft);
    }

    // ── Sending, idempotency, resume ─────────────────────

    [Fact]
    public async Task Process_SendsEachRecipientOnce_EvenWhenRunTwice()
    {
        AddUser("anna@example.com");
        await Start(AddMailing());
        var ids = (await Select()).Value;

        foreach (var id in ids)
        {
            await Process(id);
            await Process(id);
        }

        await _email.Received(2).SendMailingEmailAsync(Arg.Any<string>(), Arg.Any<EmailPreview>(), Arg.Any<MailingUnsubscribe>(), Arg.Any<CancellationToken>());
        _context.MailingRecipients.Should().OnlyContain(r => r.Status == MailingRecipientStatus.Sent && r.Attempts == 1);
    }

    [Fact]
    public async Task Process_DoesNotSendARecipientWhoseSendIsInProgress()
    {
        await Start(AddMailing());
        var recipient = _context.MailingRecipients.Single();
        recipient.AttemptStartedOnUtc = DateTimeOffset.UtcNow;
        await _context.SaveChangesAsync();

        await Process(recipient.Id);

        await _email.DidNotReceive().SendMailingEmailAsync(Arg.Any<string>(), Arg.Any<EmailPreview>(), Arg.Any<MailingUnsubscribe>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Select_MarksInterruptedSendsAsFailed_InsteadOfResending()
    {
        await Start(AddMailing());
        var recipient = _context.MailingRecipients.Single();
        recipient.AttemptStartedOnUtc = DateTimeOffset.UtcNow.AddMinutes(-30);
        await _context.SaveChangesAsync();

        var batch = await Select();

        batch.Value.Should().BeEmpty();
        recipient.Status.Should().Be(MailingRecipientStatus.Failed);
        recipient.Error.Should().Contain("kan redan ha skickats");
    }

    [Fact]
    public async Task PauseAndResume_StopsAndContinuesSending()
    {
        AddUser("anna@example.com");
        var mailing = AddMailing();
        await Start(mailing);
        var change = new ChangeMailingStateCommandHandler(_context, _admin, NullLogger<ChangeMailingStateCommandHandler>.Instance);

        (await change.Handle(new ChangeMailingStateCommand(mailing.Id, MailingStateAction.Pause))).IsSuccess.Should().BeTrue();
        (await Select()).Value.Should().BeEmpty();

        (await change.Handle(new ChangeMailingStateCommand(mailing.Id, MailingStateAction.Resume))).IsSuccess.Should().BeTrue();
        (await Select()).Value.Should().HaveCount(2);
    }

    [Fact]
    public async Task Cancel_SkipsEveryoneNotYetSent()
    {
        AddUser("anna@example.com");
        var mailing = AddMailing();
        await Start(mailing);

        await new ChangeMailingStateCommandHandler(_context, _admin, NullLogger<ChangeMailingStateCommandHandler>.Instance)
            .Handle(new ChangeMailingStateCommand(mailing.Id, MailingStateAction.Cancel));

        mailing.Status.Should().Be(MailingStatus.Cancelled);
        _context.MailingRecipients.Should().OnlyContain(r => r.Status == MailingRecipientStatus.Skipped);
    }

    [Fact]
    public async Task Select_CompletesTheMailingWhenNobodyIsLeft()
    {
        var mailing = AddMailing();
        await Start(mailing);
        await SendAll();

        await Select();

        mailing.Status.Should().Be(MailingStatus.Completed);
        mailing.CompletedOnUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task RetryFailed_QueuesFailedRecipientsAgain()
    {
        _email.SendMailingEmailAsync(Arg.Any<string>(), Arg.Any<EmailPreview>(), Arg.Any<MailingUnsubscribe>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(ContactErrors.EmailSendFailed), Result.Success());
        var mailing = AddMailing();
        await Start(mailing);
        await SendAll();
        await Select(); // completes with one failure
        mailing.Status.Should().Be(MailingStatus.Completed);

        var retried = await new RetryFailedMailingRecipientsCommandHandler(_context, _admin)
            .Handle(new RetryFailedMailingRecipientsCommand(mailing.Id));
        await SendAll();

        retried.Value.Should().Be(1);
        _context.MailingRecipients.Single().Status.Should().Be(MailingRecipientStatus.Sent);
    }

    [Fact]
    public async Task Process_SkipsSomeoneWhoOptedOutAfterTheStart()
    {
        var anna = AddUser("anna@example.com");
        await Start(AddMailing());
        anna.NewsEmails = false;
        await _context.SaveChangesAsync();

        await SendAll();

        _context.MailingRecipients.Single(r => r.UserId == anna.Id).Status.Should().Be(MailingRecipientStatus.Skipped);
    }

    // ── Pacing ───────────────────────────────────────────

    [Theory]
    [InlineData(30, 280, 0, 30)]
    [InlineData(30, 280, 270, 10)]
    [InlineData(30, 280, 280, 0)]
    [InlineData(30, 280, 400, 0)]
    public void BatchSize_RespectsPerMinuteAndTheDailyLimit(int perMinute, int daily, int sent, int expected) =>
        MailingAudiences.BatchSize(perMinute, daily, sent).Should().Be(expected);

    [Fact]
    public async Task Select_TakesAtMostPerMinute_AndStopsAtTheDailyLimit()
    {
        for (var i = 0; i < 5; i++)
        {
            AddUser($"user{i}@example.com");
        }

        _settings.PerMinute.Returns(2);
        await Start(AddMailing());

        (await Select()).Value.Should().HaveCount(2);

        _settings.DailyLimit.Returns(1);
        var sent = _context.MailingRecipients.First();
        sent.Status = MailingRecipientStatus.Sent;
        sent.SentOnUtc = DateTimeOffset.UtcNow;
        await _context.SaveChangesAsync();

        (await Select()).Value.Should().BeEmpty();
    }

    // ── Bonus credit ─────────────────────────────────────

    [Fact]
    public async Task Bonus_IsGrantedOncePerUserAndMailing_AfterASuccessfulSend()
    {
        var anna = AddUser("anna@example.com");
        var mailing = AddMailing(bonus: true);
        await Start(mailing);
        var recipient = _context.MailingRecipients.Single(r => r.UserId == anna.Id);

        await Process(recipient.Id);
        recipient.Status = MailingRecipientStatus.Pending; // simulate an accidental second run
        recipient.BonusGrantedOnUtc = null;
        await _context.SaveChangesAsync();
        await Process(recipient.Id);

        _context.Credits.Count(c => c.UserId == anna.Id && c.Source == CreditSources.MailingBonus).Should().Be(1);
        _context.Credits.Single(c => c.UserId == anna.Id).ExternalReference.Should().Be(CreditSources.MailingBonusReference(mailing.Id));
    }

    [Fact]
    public async Task Bonus_IsNotGrantedWhenSendingFails()
    {
        _email.SendMailingEmailAsync(Arg.Any<string>(), Arg.Any<EmailPreview>(), Arg.Any<MailingUnsubscribe>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(ContactErrors.EmailSendFailed));
        AddUser("anna@example.com");
        await Start(AddMailing(bonus: true));

        await SendAll();

        _context.Credits.Should().BeEmpty();
        _context.MailingRecipients.Should().OnlyContain(r => r.Status == MailingRecipientStatus.Failed);
    }

    [Fact]
    public async Task Bonus_IsNotGrantedForATestOnlyMailing()
    {
        await Start(AddMailing(MailingAudience.TestOnly, bonus: true));

        await SendAll();

        _context.Credits.Should().BeEmpty();
    }

    // ── Unsubscribe ──────────────────────────────────────

    [Fact]
    public void Token_RoundTrips_AndRejectsForgedOrMalformedTokens()
    {
        var userId = Guid.NewGuid();
        var token = _tokens.Create(userId);

        _tokens.Validate(token).Should().Be(userId);
        _tokens.Validate(null).Should().BeNull();
        _tokens.Validate("not-a-token").Should().BeNull();
        _tokens.Validate(new MailingUnsubscribeTokens("another-secret-that-is-long-enough-0123456789").Create(userId)).Should().BeNull();

        var tampered = token.ToCharArray();
        tampered[30] = tampered[30] == 'A' ? 'B' : 'A'; // inside the MAC (the last character carries padding bits)
        _tokens.Validate(new string(tampered)).Should().BeNull();
    }

    [Fact]
    public async Task Unsubscribe_TurnsOffNews_AndResubscribeTurnsItBackOn()
    {
        var anna = AddUser("anna@example.com");
        var handler = new SetNewsSubscriptionCommandHandler(_context, _tokens, NullLogger<SetNewsSubscriptionCommandHandler>.Instance);
        var token = _tokens.Create(anna.Id);

        var off = await handler.Handle(new SetNewsSubscriptionCommand(token, Subscribed: false));
        anna.NewsEmails.Should().BeFalse();
        off.Value.MaskedEmail.Should().Be("an***@example.com");

        await handler.Handle(new SetNewsSubscriptionCommand(token, Subscribed: true));
        anna.NewsEmails.Should().BeTrue();
        anna.QuizReadyEmails.Should().BeTrue("service emails aren't affected");
    }

    [Fact]
    public async Task Unsubscribe_WithAnInvalidToken_Fails()
    {
        var result = await new SetNewsSubscriptionCommandHandler(_context, _tokens, NullLogger<SetNewsSubscriptionCommandHandler>.Instance)
            .Handle(new SetNewsSubscriptionCommand("forged", Subscribed: false));

        result.ApplicationError.Should().Be(MailingErrors.InvalidToken);
    }

    [Fact]
    public void MailingEmail_HasOneClickListUnsubscribeHeaders()
    {
        var userId = Guid.NewGuid();
        using var message = _realEmail.BuildMessage(
            "anna@example.com", "Hej", "<p>Hej</p>", unsubscribe: _composer.Unsubscribe(userId));

        var header = message.Headers["List-Unsubscribe"];
        header.Should().Contain("<https://api.quizlas.se/api/mailings/unsubscribe?token=");
        header.Should().Contain("<mailto:me@blomqvistniklas.se?subject=Avregistrera>");
        message.Headers["List-Unsubscribe-Post"].Should().Be("List-Unsubscribe=One-Click");
    }

    [Fact]
    public void MailingEmail_WithoutApiBaseUrl_OffersOnlyMailto()
    {
        _settings.ApiBaseUrl.Returns((Uri?)null);
        using var message = _realEmail.BuildMessage(
            "anna@example.com", "Hej", "<p>Hej</p>", unsubscribe: _composer.Unsubscribe(Guid.NewGuid()));

        message.Headers["List-Unsubscribe"].Should().Be("<mailto:me@blomqvistniklas.se?subject=Avregistrera>");
        message.Headers.Contains("List-Unsubscribe-Post").Should().BeFalse();
    }

    [Fact]
    public void ServiceEmails_HaveNoListUnsubscribeHeader()
    {
        using var message = _realEmail.BuildMessage("anna@example.com", "Hej", "<p>Hej</p>");

        message.Headers.Contains("List-Unsubscribe").Should().BeFalse();
    }

    // ── Admin only ───────────────────────────────────────

    [Fact]
    public async Task NonAdmins_CannotCreateStartOrListMailings()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAdmin.Returns(false);
        user.UserId.Returns(Guid.NewGuid());
        var mailing = AddMailing();

        var save = await new SaveMailingCommandHandler(_context, user)
            .Handle(new SaveMailingCommand { Name = "x", Subject = "x", Body = "x" });
        var start = await new StartMailingCommandHandler(_context, user, NullLogger<StartMailingCommandHandler>.Instance)
            .Handle(new StartMailingCommand(mailing.Id));
        var list = await new GetMailingsQueryHandler(_context, user).Handle(new GetMailingsQuery());

        save.ApplicationError.Should().Be(UserErrors.NotAuthorized);
        start.ApplicationError.Should().Be(UserErrors.NotAuthorized);
        list.ApplicationError.Should().Be(UserErrors.NotAuthorized);
        mailing.Status.Should().Be(MailingStatus.Draft);
    }

    // ── Markup and escaping ──────────────────────────────

    [Fact]
    public void Markup_EscapesHtml_AndDropsUnsafeLinks()
    {
        var html = MailingMarkup.Render(
            "<script>alert(1)</script>\n\n[klicka](javascript:alert(1)) och [ok](https://www.quizlas.se/spela)\n\n[[Knapp]](data:text/html,x)",
            Site).Html;

        html.Should().NotContain("<script>").And.Contain("&lt;script&gt;");
        html.Should().NotContain("javascript:").And.NotContain("data:text");
        html.Should().Contain("href=\"https://www.quizlas.se/spela\"");
        html.Should().Contain(">Knapp<"); // the unsafe button is plain text
    }

    [Fact]
    public void Markup_RendersHeadingsBoldListsButtonsAndUrlVariables()
    {
        var rendered = MailingMarkup.Render(
            "# Hej {förnamn}!\n\n**Nytt** 🎉\n\n- Party\n- Frågesport\n\n## Villkor\n\n---\n\n[[Spela nu]]({spelaUrl})\n\n[Inställningar](/settings)",
            Site);

        rendered.Heading.Should().Be("Hej {förnamn}!");
        rendered.Html.Should().Contain("<strong>Nytt</strong> 🎉")
            .And.Contain("<li style=\"margin: 0 0 6px;\">Party</li>")
            .And.Contain("<h3")
            .And.Contain("<hr")
            .And.Contain("href=\"{spelaUrl}\"")
            .And.Contain("href=\"https://www.quizlas.se/settings\"");
    }

    [Fact]
    public void Compose_EscapesAUsersName_AndFillsInVariables()
    {
        var evil = AddUser("evil@example.com", firstName: "<img src=x onerror=alert(1)>");
        var mailing = AddMailing(body: "# Hej {förnamn}\n\nVillkoren gäller från {villkorsdatum}.\n\n[[Spela]]({spelaUrl})");

        var email = _composer.Compose(mailing, evil.Id, evil.FirstName, new DateTimeOffset(2026, 10, 18, 10, 0, 0, TimeSpan.Zero));

        email.Html.Should().NotContain("<img src=x").And.Contain("&lt;img src=x onerror=alert(1)&gt;");
        email.Html.Should().Contain("17 november 2026");
        email.Html.Should().Contain("href=\"https://www.quizlas.se/spela\"");
        email.Html.Should().Contain("/avregistrera?token=");
        email.Subject.Should().Be("Nyheter för <img src=x onerror=alert(1)>"); // plain-text header, not HTML
    }

    [Fact]
    public void Compose_UsesTheFallbackGreeting_WhenThereIsNoFirstName()
    {
        var email = _composer.Compose("Hej {förnamn}", string.Empty, "Hej {förnamn}!", Guid.NewGuid(), " ", DateTimeOffset.UtcNow);

        email.Subject.Should().Be("Hej där");
    }

    [Theory]
    [InlineData("2026-10-18T10:00:00+00:00", "17 november 2026")]
    [InlineData("2026-10-18T22:30:00+00:00", "18 november 2026")] // already 19 Oct in Stockholm (CEST)
    [InlineData("2026-12-31T23:30:00+00:00", "31 januari 2027")]   // already 1 Jan in Stockholm (CET)
    public void TermsDateFor_UsesSwedishDateWithoutTheOsTimeZoneDatabase(string sentOn, string expected)
    {
        MailingComposer.TermsDateFor(DateTimeOffset.Parse(sentOn, System.Globalization.CultureInfo.InvariantCulture))
            .Should().Be(expected);
    }
}
