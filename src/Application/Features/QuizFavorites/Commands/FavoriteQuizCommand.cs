using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizFavorites.Commands;

/// <summary>
/// Adds the current user's bookmark on an approved quiz. Idempotent — calling twice
/// returns the same state without creating a second row. Returns the updated count.
/// </summary>
public sealed record FavoriteQuizCommand : ICommand<QuizFavoriteDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class FavoriteQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<FavoriteQuizCommand, QuizFavoriteDto>
{
    public async Task<Result<QuizFavoriteDto>> Handle(FavoriteQuizCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<QuizFavoriteDto>(UserErrors.NotAuthorized);
        }

        var quiz = await context.Quizzes
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizFavoriteDto>(QuizErrors.NotFound);
        }

        if (quiz.PublicationStatus != PublicationStatus.Approved)
        {
            // Mirrors the rating rule: only public quizzes are bookmarkable.
            return Result.Failure<QuizFavoriteDto>(QuizErrors.NotFound);
        }

        var existing = await context.QuizFavorites
            .AnyAsync(f => f.QuizId == command.QuizId && f.UserId == currentUser.UserId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (!existing)
        {
            context.QuizFavorites.Add(new QuizFavorite
            {
                QuizId = command.QuizId,
                UserId = currentUser.UserId.Value
            });
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            cacheInvalidation.InvalidateQuiz(command.QuizId);
            cacheInvalidation.InvalidatePublicQuizzes();
        }

        var count = await context.QuizFavorites
            .CountAsync(f => f.QuizId == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        return new QuizFavoriteDto { Count = count, Favorited = true };
    }
}
