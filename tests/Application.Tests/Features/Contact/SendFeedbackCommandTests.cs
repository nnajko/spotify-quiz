using Application.Common.Interfaces;
using Application.Features.Contact.Commands;
using Application.Features.Contact.Queries;

using Common.Tests.Fixtures;

using Domain.Entities;
using Domain.Enums;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Xunit;

namespace Application.Tests.Features.Contact;

public sealed class SendFeedbackCommandTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly IContactEmailSettings _settings = Substitute.For<IContactEmailSettings>();
    private readonly IRateLimitService _rateLimit = Substitute.For<IRateLimitService>();

    public SendFeedbackCommandTests()
    {
        _rateLimit.TryAcquire(default!, default!, default, default).ReturnsForAnyArgs(true);
        _settings.SendEmailNotifications.Returns(true);
    }

    public void Dispose() => _context.Dispose();

    private SendFeedbackCommandHandler Handler() =>
        new(_context, _currentUser, _email, _settings, _rateLimit, NullLogger<SendFeedbackCommandHandler>.Instance);

    [Fact]
    public async Task Anonymous_feedback_is_stored_as_feedback_without_an_email_notification()
    {
        var result = await Handler().Handle(new SendFeedbackCommand
        {
            Message = "Kul!",
            Rating = 4,
            PagePath = "/avregistrera?token=secret#x",
            DeviceKind = "mobile",
            ClientIp = "1.2.3.4"
        });

        result.IsSuccess.Should().BeTrue();
        var stored = await _context.ContactMessages.SingleAsync();
        stored.Kind.Should().Be(ContactMessageKind.Feedback);
        stored.Email.Should().BeEmpty();
        stored.Rating.Should().Be(4);
        stored.PagePath.Should().Be("/avregistrera");
        await _email.DidNotReceiveWithAnyArgs().SendContactEmailAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Signed_in_feedback_uses_the_account_email()
    {
        var user = new User { Email = "anna@example.com", PasswordHash = "x", FirstName = "Anna", LastName = "A" };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        _currentUser.UserId.Returns(user.Id);

        await Handler().Handle(new SendFeedbackCommand { Message = "Hej", Email = "other@example.com" });

        (await _context.ContactMessages.SingleAsync()).Email.Should().Be("anna@example.com");
        await _email.Received().SendContactEmailAsync("anna@example.com", Arg.Is<string>(m => m.Contains("[Tyck till]")), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Honeypot_and_rate_limit_succeed_silently_without_storing()
    {
        await Handler().Handle(new SendFeedbackCommand { Message = "spam", Website = "http://spam" });
        _rateLimit.TryAcquire(default!, default!, default, default).ReturnsForAnyArgs(false);
        await Handler().Handle(new SendFeedbackCommand { Message = "flood", ClientIp = "1.2.3.4" });

        (await _context.ContactMessages.CountAsync()).Should().Be(0);
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("", 5, false)]
    [InlineData(null, 3, true)]
    [InlineData("Bra", null, true)]
    public void Validator_needs_a_message_or_a_valid_rating(string? message, int? rating, bool valid)
    {
        new SendFeedbackCommandValidator().Validate(new SendFeedbackCommand { Message = message, Rating = rating })
            .IsValid.Should().Be(valid);
    }

    [Fact]
    public void Validator_caps_length_and_checks_device_and_page()
    {
        var validator = new SendFeedbackCommandValidator();

        validator.Validate(new SendFeedbackCommand { Message = new string('a', SendFeedbackCommandValidator.MaxMessageLength + 1) }).IsValid.Should().BeFalse();
        validator.Validate(new SendFeedbackCommand { Message = "x", DeviceKind = "fridge" }).IsValid.Should().BeFalse();
        validator.Validate(new SendFeedbackCommand { Message = "x", PagePath = "https://evil.example" }).IsValid.Should().BeFalse();
        validator.Validate(new SendFeedbackCommand { Message = "x", Email = "nope" }).IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Admin_inbox_can_filter_on_feedback()
    {
        _context.ContactMessages.AddRange(
            new ContactMessage { Email = "a@example.com", Message = "Kontakt" },
            new ContactMessage { Email = string.Empty, Message = "Tyck till", Kind = ContactMessageKind.Feedback, Rating = 2, PagePath = "/spela" });
        await _context.SaveChangesAsync();

        var result = await new GetContactMessagesQueryHandler(_context).Handle(new GetContactMessagesQuery { Kind = ContactMessageKind.Feedback });

        var item = result.Value.Items.Should().ContainSingle().Subject;
        item.Kind.Should().Be("Feedback");
        item.Rating.Should().Be(2);
        item.PagePath.Should().Be("/spela");
    }
}
