using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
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
    ITokenProvider tokenProvider
) : ICommandHandler<LoginUserCommand, Token>
{
    public async Task<Result<Token>> Handle(LoginUserCommand command, CancellationToken cancellationToken = default)
    {
        var user = await context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Email == command.Email, cancellationToken)
            .ConfigureAwait(false);

        if (user == null)
        {
            return Result.Failure<Token>(UserErrors.InvalidCredentials);
        }

        var verified = passwordHasher.Verify(command.Password, user.PasswordHash);
        if (!verified)
        {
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
            Token = refreshTokenResult.Value,
            ExpiresOnUtc = DateTimeOffset.UtcNow.AddDays(7)
        };

        context.RefreshTokens.Add(refreshToken);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new Token(accessTokenResult.Value, refreshTokenResult.Value);
    }
}