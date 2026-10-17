using System.Security.Cryptography;
using System.Text;

using Application.Abstractions.Interfaces;
using Application.Features.Users.Commands;

using Common.Tests.Fixtures;

using Domain.Entities;

using FluentAssertions;

using NSubstitute;

using SharedKernel;
using SharedKernel.Errors;

using Xunit;

namespace Application.Tests.Features.Users.Commands;

public sealed class RefreshTokenHashingTests : IDisposable
{
    private readonly MockDbContext _context = MockDbContext.Create();
    private readonly ITokenProvider _tokenProvider = Substitute.For<ITokenProvider>();

    public RefreshTokenHashingTests()
    {
        _tokenProvider.Create(Arg.Any<User>()).Returns(Result.Success("access"));
        _tokenProvider.GenerateRefreshToken().Returns(Result.Success("rotated"));
    }

    private static string Hash(string raw) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

    private async Task<User> AddUserWithTokenAsync(string storedToken)
    {
        var user = new User { Email = "a@example.com", FirstName = "A", LastName = "B", PasswordHash = "x" };
        _context.Users.Add(user);
        _context.RefreshTokens.Add(new RefreshToken { UserId = user.Id, Token = storedToken, ExpiresOnUtc = DateTimeOffset.UtcNow.AddDays(1) });
        await _context.SaveChangesAsync().ConfigureAwait(false);
        return user;
    }

    [Fact]
    public async Task Refresh_WithHashedStoredToken_RotatesAndStoresTheNewHash()
    {
        await AddUserWithTokenAsync(Hash("original"));
        var handler = new LoginUserWithRefreshTokenCommandHandler(_context, _tokenProvider);

        var result = await handler.Handle(new LoginUserWithRefreshTokenCommand { RefreshToken = "original" });

        result.IsSuccess.Should().BeTrue();
        result.Value.RefreshToken.Should().Be("rotated");
        _context.RefreshTokens.Single().Token.Should().Be(Hash("rotated"));
    }

    [Fact]
    public async Task Refresh_WithLegacyRawStoredToken_StillWorksAndIsUpgradedToAHash()
    {
        await AddUserWithTokenAsync("legacy-raw");
        var handler = new LoginUserWithRefreshTokenCommandHandler(_context, _tokenProvider);

        var result = await handler.Handle(new LoginUserWithRefreshTokenCommand { RefreshToken = "legacy-raw" });

        result.IsSuccess.Should().BeTrue();
        _context.RefreshTokens.Single().Token.Should().Be(Hash("rotated"));
    }

    [Fact]
    public async Task Refresh_WithTheStoredHashItself_IsRejected()
    {
        // Someone who reads the database only has hashes, which must not work as tokens.
        await AddUserWithTokenAsync(Hash("original"));
        var handler = new LoginUserWithRefreshTokenCommandHandler(_context, _tokenProvider);

        var result = await handler.Handle(new LoginUserWithRefreshTokenCommand { RefreshToken = Hash("original") });

        result.IsFailure.Should().BeTrue();
        result.ApplicationError.Should().Be(UserErrors.TokenExpired);
    }

    [Fact]
    public async Task Logout_WithRawToken_RemovesTheHashedRow()
    {
        await AddUserWithTokenAsync(Hash("original"));
        var handler = new LogoutUserCommandHandler(_context);

        var result = await handler.Handle(new LogoutUserCommand { RefreshToken = "original" });

        result.IsSuccess.Should().BeTrue();
        _context.RefreshTokens.Should().BeEmpty();
    }

    public void Dispose() => _context.Dispose();
}
