using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;
using Application.Features.Users.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Users.Commands;

public sealed class LoginUserCommandHandlerTests : IDisposable
{
    private readonly MockDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenProvider _tokenProvider;
    private readonly IRateLimitService _rateLimitService;
    private readonly LoginUserCommandHandler _handler;

    public LoginUserCommandHandlerTests()
    {
        _context = MockDbContext.Create();
        _passwordHasher = Substitute.For<IPasswordHasher>();
        _tokenProvider = Substitute.For<ITokenProvider>();
        _rateLimitService = Substitute.For<IRateLimitService>();
        _handler = new LoginUserCommandHandler(_context, _passwordHasher, _tokenProvider, _rateLimitService);
    }

    [Fact]
    public async Task Handle_WhenRateLimited_ReturnsLoginRateLimitedWithoutCheckingPassword()
    {
        // Arrange
        _rateLimitService.IsRateLimited("login-failed", "test@example.com", Arg.Any<int>(), Arg.Any<int>())
            .Returns(true);

        var command = new LoginUserCommand
        {
            Email = " Test@Example.com ",
            Password = "password123"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(UserErrors.LoginRateLimited);
        _passwordHasher.DidNotReceiveWithAnyArgs().Verify(default!, default!);
    }

    [Fact]
    public async Task Handle_WhenPasswordIncorrect_RecordsFailedAttemptForNormalizedEmail()
    {
        // Arrange
        var command = new LoginUserCommand
        {
            Email = "Someone@Example.com",
            Password = "password123"
        };

        // Act
        await _handler.Handle(command);

        // Assert
        _rateLimitService.Received(1).RecordRequest("login-failed", "someone@example.com");
    }

    [Fact]
    public async Task Handle_WhenUserNotFound_ReturnsInvalidCredentials()
    {
        // Arrange
        var command = new LoginUserCommand
        {
            Email = "nonexistent@example.com",
            Password = "password123"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(UserErrors.InvalidCredentials);
    }

    [Fact]
    public async Task Handle_WhenPasswordIncorrect_ReturnsInvalidCredentials()
    {
        // Arrange
        var user = new User
        {
            Email = "test@example.com",
            FirstName = "Test",
            LastName = "User",
            PasswordHash = "correct-hash"
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        _passwordHasher.Verify("wrong-password", "correct-hash").Returns(false);

        var command = new LoginUserCommand
        {
            Email = "test@example.com",
            Password = "wrong-password"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(UserErrors.InvalidCredentials);
    }

    [Fact]
    public async Task Handle_WhenCredentialsValid_ReturnsToken()
    {
        // Arrange
        var user = new User
        {
            Email = "test@example.com",
            FirstName = "Test",
            LastName = "User",
            PasswordHash = "correct-hash",
            EmailVerifiedOnUtc = DateTimeOffset.UtcNow
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        _passwordHasher.Verify("correct-password", "correct-hash").Returns(true);
        _tokenProvider.Create(Arg.Any<User>()).Returns(Result.Success("access-token"));
        _tokenProvider.GenerateRefreshToken().Returns(Result.Success("refresh-token"));

        var command = new LoginUserCommand
        {
            Email = "test@example.com",
            Password = "correct-password"
        };

        // Act
        var result = await _handler.Handle(command);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.AccessToken.Should().Be("access-token");
        result.Value.RefreshToken.Should().Be("refresh-token");
    }

    [Fact]
    public async Task Handle_WhenLoginSuccessful_CreatesRefreshToken()
    {
        // Arrange
        var user = new User
        {
            Email = "test@example.com",
            FirstName = "Test",
            LastName = "User",
            PasswordHash = "correct-hash",
            EmailVerifiedOnUtc = DateTimeOffset.UtcNow
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        _passwordHasher.Verify("correct-password", "correct-hash").Returns(true);
        _tokenProvider.Create(Arg.Any<User>()).Returns(Result.Success("access-token"));
        _tokenProvider.GenerateRefreshToken().Returns(Result.Success("refresh-token"));

        var command = new LoginUserCommand
        {
            Email = "test@example.com",
            Password = "correct-password"
        };

        // Act
        await _handler.Handle(command);

        // Assert
        var refreshToken = _context.RefreshTokens.FirstOrDefault(r => r.UserId == user.Id);
        refreshToken.Should().NotBeNull();
        // Stored as a hash, never the token the client received
        refreshToken!.Token.Should().NotBe("refresh-token");
        refreshToken.Token.Should().Be(Convert.ToHexStringLower(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("refresh-token"))));
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}