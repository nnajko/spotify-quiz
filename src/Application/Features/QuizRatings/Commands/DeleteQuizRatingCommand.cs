using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizRatings.Commands;

/// <summary>Removes the current user's rating on a quiz. Idempotent — succeeds even if no row exists.</summary>
public sealed record DeleteQuizRatingCommand : ICommand<QuizRatingDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class DeleteQuizRatingCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<DeleteQuizRatingCommand, QuizRatingDto>
{
    private const int MinRatingsForAverage = 3;

    public async Task<Result<QuizRatingDto>> Handle(DeleteQuizRatingCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<QuizRatingDto>(UserErrors.NotAuthorized);
        }

        var existing = await context.QuizRatings
            .FirstOrDefaultAsync(r => r.QuizId == command.QuizId && r.UserId == currentUser.UserId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            context.QuizRatings.Remove(existing);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            cacheInvalidation.InvalidateQuiz(command.QuizId);
            cacheInvalidation.InvalidatePublicQuizzes();
        }

        var ratings = await context.QuizRatings
            .Where(r => r.QuizId == command.QuizId)
            .Select(r => r.Stars)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new QuizRatingDto
        {
            Average = ratings.Count >= MinRatingsForAverage ? ratings.Average() : null,
            Count = ratings.Count,
            MyStars = null
        };
    }
}
