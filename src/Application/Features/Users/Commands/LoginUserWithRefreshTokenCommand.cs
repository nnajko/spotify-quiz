using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record LoginUserWithRefreshTokenCommand : ICommand<Token>
{
    public required string RefreshToken { get; init; }
}

internal sealed class LoginUserWithRefreshTokenCommandHandler(
    IApplicationDbContext context,
    ITokenProvider tokenProvider
) : ICommandHandler<LoginUserWithRefreshTokenCommand, Token>
{
    public async Task<Result<Token>> Handle(LoginUserWithRefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        var tokenHash = RefreshTokenHashing.Hash(command.RefreshToken);
        var refreshToken = await context.RefreshTokens
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Token == tokenHash || (x.Token == command.RefreshToken && x.Token.Length != RefreshTokenHashing.HashLength), cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (refreshToken == null || refreshToken.User == null || refreshToken.ExpiresOnUtc < DateTimeOffset.UtcNow)
        {
            return Result.Failure<Token>(UserErrors.TokenExpired);
        }

        var accessTokenResult = tokenProvider.Create(refreshToken.User);
        if (accessTokenResult.IsFailure)
        {
            return Result.Failure<Token>(accessTokenResult.ApplicationError);
        }

        var refreshTokenResult = tokenProvider.GenerateRefreshToken();
        if (refreshTokenResult.IsFailure)
        {
            return Result.Failure<Token>(refreshTokenResult.ApplicationError);
        }

        refreshToken.Refresh(RefreshTokenHashing.Hash(refreshTokenResult.Value), DateTimeOffset.UtcNow.AddDays(7));

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new Token(accessTokenResult.Value, refreshTokenResult.Value);
    }
}