using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record LogoutUserCommand : ICommand
{
    public required string RefreshToken { get; init; }
}

internal sealed class LogoutUserCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<LogoutUserCommand>
{
    public async Task<Result> Handle(LogoutUserCommand command, CancellationToken cancellationToken = default)
    {
        var tokenHash = RefreshTokenHashing.Hash(command.RefreshToken);
        var refreshToken = await context.RefreshTokens
            .FirstOrDefaultAsync(x => x.Token == tokenHash || (x.Token == command.RefreshToken && x.Token.Length != RefreshTokenHashing.HashLength), cancellationToken)
            .ConfigureAwait(false);

        if (refreshToken == null)
        {
            return Result.Failure(UserErrors.TokenExpired);
        }

        context.RefreshTokens.Remove(refreshToken);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}