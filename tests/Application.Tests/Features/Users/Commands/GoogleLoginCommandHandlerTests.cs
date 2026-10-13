using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Features.Users.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Users.Commands;

public sealed class GoogleLoginCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly IGoogleTokenValidator _validator;
    private readonly ITokenProvider _tokenProvider;
    private readonly ICreditService _creditService;
    private readonly IEmailService _emailService;
    private readonly GoogleLoginCommandHandler _handler;

    public GoogleLoginCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _validator = Substitute.For<IGoogleTokenValidator>();
        _validator.IsEnabled.Returns(true);
        _tokenProvider = Substitute.For<ITokenProvider>();
        _tokenProvider.Create(Arg.Any<User>()).Returns(Result.Create("access"));
        _tokenProvider.GenerateRefreshToken().Returns(Result.Create("refresh"));
        _creditService = Substitute.For<ICreditService>();
        // The handler only logs the grant result; a failure keeps the test free of Credit setup
        _creditService.GrantCreditAsync(default, default!, ct: default)
            .ReturnsForAnyArgs(Result.Failure<Credit>(ApplicationError.NullValue));
        _emailService = Substitute.For<IEmailService>();
        _emailService.SendWelcomeEmailAsync(default!, default!, default!, default).ReturnsForAnyArgs(Result.Success());
        _emailService.SendAdminNewUserNotificationAsync(default!, default!, default!, default).ReturnsForAnyArgs(Result.Success());
        _handler = new GoogleLoginCommandHandler(
            _context, _validator, _tokenProvider, _creditService, _emailService,
            NullLogger<GoogleLoginCommandHandler>.Instance);
    }

    private void GivenGoogleIdentity(string subject = "google-sub", string email = "Anna@Example.com", bool emailVerified = true) =>
        _validator.ValidateAsync("id-token", Arg.Any<CancellationToken>())
            .Returns(Result.Create(new GoogleIdentity(subject, email, emailVerified, "Anna", "Andersson")));

    private static GoogleLoginCommand Command(string language = "sv") => new() { IdToken = "id-token", Language = language };

    [Fact]
    public async Task Handle_WhenDisabled_ReturnsDisabled()
    {
        _validator.IsEnabled.Returns(false);

        var result = await _handler.Handle(Command());

        result.ApplicationError.Should().Be(UserErrors.GoogleSignInDisabled);
        await _validator.DidNotReceiveWithAnyArgs().ValidateAsync(default!, default);
    }

    [Fact]
    public async Task Handle_InvalidToken_ReturnsValidatorError()
    {
        _validator.ValidateAsync("id-token", Arg.Any<CancellationToken>())
            .Returns(Result.Failure<GoogleIdentity>(UserErrors.InvalidGoogleToken));

        var result = await _handler.Handle(Command());

        result.ApplicationError.Should().Be(UserErrors.InvalidGoogleToken);
        (await _context.Users.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Handle_UnverifiedGoogleEmail_IsRejected()
    {
        GivenGoogleIdentity(emailVerified: false);

        var result = await _handler.Handle(Command());

        result.ApplicationError.Should().Be(UserErrors.GoogleEmailNotVerified);
        (await _context.Users.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Handle_NewUser_CreatesVerifiedAccountWithWelcomeCredit()
    {
        GivenGoogleIdentity();

        var result = await _handler.Handle(Command("en"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new Application.Common.Models.Token("access", "refresh"));

        var user = await _context.Users.SingleAsync();
        user.Email.Should().Be("anna@example.com");
        user.IsEmailVerified.Should().BeTrue();
        user.GoogleSubject.Should().Be("google-sub");
        user.PasswordHash.Should().Be(User.UnusablePasswordHash);
        user.FirstName.Should().Be("Anna");
        user.LastName.Should().Be("Andersson");
        user.LanguagePreference.Should().Be("en");

        await _creditService.Received(1).GrantCreditAsync(user.Id, "registration_bonus", ct: Arg.Any<CancellationToken>());
        (await _context.RefreshTokens.CountAsync(t => t.UserId == user.Id)).Should().Be(1);
    }

    [Fact]
    public async Task Handle_ExistingVerifiedAccount_LinksWithoutNewCredit()
    {
        var existing = new User
        {
            Email = "anna@example.com",
            PasswordHash = "hash-salt",
            FirstName = "Anna",
            LastName = "A",
            EmailVerifiedOnUtc = DateTimeOffset.UtcNow.AddDays(-10)
        };
        _context.Users.Add(existing);
        await _context.SaveChangesAsync();
        GivenGoogleIdentity();

        var result = await _handler.Handle(Command());

        result.IsSuccess.Should().BeTrue();
        var user = await _context.Users.SingleAsync();
        user.GoogleSubject.Should().Be("google-sub");
        user.PasswordHash.Should().Be("hash-salt");
        await _creditService.DidNotReceiveWithAnyArgs().GrantCreditAsync(default, default!, ct: default);
    }

    [Fact]
    public async Task Handle_ExistingUserBySubject_LogsInEvenIfEmailChanged()
    {
        var existing = new User
        {
            Email = "old@example.com",
            PasswordHash = User.UnusablePasswordHash,
            FirstName = "Anna",
            LastName = "A",
            EmailVerifiedOnUtc = DateTimeOffset.UtcNow,
            GoogleSubject = "google-sub"
        };
        _context.Users.Add(existing);
        await _context.SaveChangesAsync();
        GivenGoogleIdentity(email: "new@example.com");

        var result = await _handler.Handle(Command());

        result.IsSuccess.Should().BeTrue();
        (await _context.Users.CountAsync()).Should().Be(1);
        _tokenProvider.Received(1).Create(Arg.Is<User>(u => u.Id == existing.Id));
    }

    [Fact]
    public async Task Handle_AccountLinkedToDifferentGoogleAccount_ReturnsConflict()
    {
        _context.Users.Add(new User
        {
            Email = "anna@example.com",
            PasswordHash = "hash-salt",
            FirstName = "Anna",
            LastName = "A",
            EmailVerifiedOnUtc = DateTimeOffset.UtcNow,
            GoogleSubject = "other-sub"
        });
        await _context.SaveChangesAsync();
        GivenGoogleIdentity();

        var result = await _handler.Handle(Command());

        result.ApplicationError.Should().Be(UserErrors.GoogleAccountConflict);
    }

    public void Dispose() => _context.Dispose();
}
