using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record DeleteUserCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteUserCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<DeleteUserCommand>
{
    public async Task<Result> Handle(DeleteUserCommand command, CancellationToken cancellationToken = default)
    {
        var user = await context.Users
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (user == null)
        {
            return Result.Failure(UserErrors.NotFound);
        }

        // Also delete associated refresh tokens
        var refreshTokens = await context.RefreshTokens
            .Where(x => x.UserId == command.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        context.RefreshTokens.RemoveRange(refreshTokens);
        context.Users.Remove(user);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
