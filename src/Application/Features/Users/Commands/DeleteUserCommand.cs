using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Party;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Commands;

public sealed record DeleteUserCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteUserCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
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

        // Check authorization: user can only delete themselves, or admin can delete anyone
        if (!currentUser.IsAdmin && currentUser.UserId != command.Id)
        {
            return Result.Failure(UserErrors.NotAuthorized);
        }

        // Also delete associated refresh tokens
        var refreshTokens = await context.RefreshTokens
            .Where(x => x.UserId == command.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Party games are private throwaway quizzes: they go with the account.
        await PartyQuizCleanup
            .DeleteAsync(context, context.Quizzes.Where(q => q.OwnerId == user.Id), cancellationToken)
            .ConfigureAwait(false);

        // Their public quizzes stay (without an owner); load them before the user is gone.
        List<Guid> publicQuizIds = await UserPublicContent
            .LoadPublicQuizIdsAsync(context, user.Id, cancellationToken)
            .ConfigureAwait(false);
        string? username = user.Username;

        context.RefreshTokens.RemoveRange(refreshTokens);
        context.Users.Remove(user);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        cacheInvalidation.InvalidateUserPublicContent(publicQuizIds, username);

        return Result.Success();
    }
}