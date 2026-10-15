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

        var count = 0;
        double? average = null;

        if (existing is not null)
        {
            context.QuizRatings.Remove(existing);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        // Aggregate in the database (no rating rows loaded) and keep the denormalized columns in sync.
        var ratings = context.QuizRatings.Where(r => r.QuizId == command.QuizId);
        count = await ratings.CountAsync(cancellationToken).ConfigureAwait(false);
        if (count > 0)
        {
            average = await ratings.AverageAsync(r => (double)r.Stars, cancellationToken).ConfigureAwait(false);
        }

        if (existing is not null)
        {
            var quiz = await context.Quizzes
                .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
                .ConfigureAwait(false);

            if (quiz is not null)
            {
                quiz.RatingCount = count;
                quiz.RatingAverage = average;
                await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            cacheInvalidation.InvalidateQuizEngagement(command.QuizId);
        }

        return new QuizRatingDto
        {
            Average = count >= MinRatingsForAverage ? average : null,
            Count = count,
            MyStars = null
        };
    }
}
