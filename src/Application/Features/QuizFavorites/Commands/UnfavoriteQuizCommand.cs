using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizFavorites.Commands;

/// <summary>Removes the current user's bookmark on a quiz. Idempotent.</summary>
public sealed record UnfavoriteQuizCommand : ICommand<QuizFavoriteDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class UnfavoriteQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UnfavoriteQuizCommand, QuizFavoriteDto>
{
    public async Task<Result<QuizFavoriteDto>> Handle(UnfavoriteQuizCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<QuizFavoriteDto>(UserErrors.NotAuthorized);
        }

        var existing = await context.QuizFavorites
            .FirstOrDefaultAsync(f => f.QuizId == command.QuizId && f.UserId == currentUser.UserId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            context.QuizFavorites.Remove(existing);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            cacheInvalidation.InvalidateQuiz(command.QuizId);
            cacheInvalidation.InvalidatePublicQuizzes();
        }

        var count = await context.QuizFavorites
            .CountAsync(f => f.QuizId == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        return new QuizFavoriteDto { Count = count, Favorited = false };
    }
}
