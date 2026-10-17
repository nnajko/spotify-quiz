using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common;
using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record LoginUserCommand : ICommand<Token>
{
    public required string Email { get; init; }
    public required string Password { get; init; }
}

internal sealed class LoginUserCommandHandler(
    IApplicationDbContext context,
    IPasswordHasher passwordHasher,
    ITokenProvider tokenProvider,
    IRateLimitService rateLimitService
) : ICommandHandler<LoginUserCommand, Token>
{
    private const int MaxFailedAttempts = 10;
    private const int FailedAttemptWindowMinutes = 15;
    private const string RateLimitKey = "login-failed";

    /// <summary>A hash of a random password, verified against when the email is unknown.</summary>
    private static string? DummyHash;

    public async Task<Result<Token>> Handle(LoginUserCommand command, CancellationToken cancellationToken = default)
    {
        var email = EmailNormalizer.Normalize(command.Email);

        // Per-account brute-force protection. Counted for unknown emails too, so the response
        // doesn't reveal whether an account exists.
        if (rateLimitService.IsRateLimited(RateLimitKey, email, MaxFailedAttempts, FailedAttemptWindowMinutes))
        {
            return Result.Failure<Token>(UserErrors.LoginRateLimited);
        }

        var user = await context.Users
            .AsNoTracking()
#pragma warning disable CA1304, CA1311, CA1862 // EF translates ToLower() to SQL lower()
            .Where(x => x.Email.ToLower() == email)
#pragma warning restore CA1304, CA1311, CA1862
            .OrderBy(x => x.EmailVerifiedOnUtc == null) // prefer the verified account if case-variants exist
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (user == null)
        {
            // Spend the same hashing time as for a real account, so response times don't reveal
            // which emails are registered.
            DummyHash ??= passwordHasher.Hash(Guid.NewGuid().ToString());
            passwordHasher.Verify(command.Password, DummyHash);
        }

        if (user == null || !passwordHasher.Verify(command.Password, user.PasswordHash))
        {
            rateLimitService.RecordRequest(RateLimitKey, email);
            return Result.Failure<Token>(UserErrors.InvalidCredentials);
        }

        if (!user.IsEmailVerified)
        {
            return Result.Failure<Token>(UserErrors.EmailNotVerified);
        }

        var accessTokenResult = tokenProvider.Create(user);
        if (accessTokenResult.IsFailure)
        {
            return Result.Failure<Token>(accessTokenResult.ApplicationError);
        }

        var refreshTokenResult = tokenProvider.GenerateRefreshToken();
        if (refreshTokenResult.IsFailure)
        {
            return Result.Failure<Token>(refreshTokenResult.ApplicationError);
        }

        var refreshToken = new RefreshToken
        {
            UserId = user.Id,
            Token = RefreshTokenHashing.Hash(refreshTokenResult.Value),
            ExpiresOnUtc = DateTimeOffset.UtcNow.AddDays(7)
        };

        context.RefreshTokens.Add(refreshToken);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new Token(accessTokenResult.Value, refreshTokenResult.Value);
    }
}