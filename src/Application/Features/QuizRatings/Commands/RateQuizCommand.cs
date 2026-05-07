using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizRatings.Commands;

/// <summary>
/// Sets the current user's 1–5 star rating on an approved quiz. Upserts: if the user
/// already rated this quiz, the existing row is updated. Returns the aggregated rating
/// shape (avg + count + the user's own stars) so the UI can refresh in one round-trip.
/// </summary>
public sealed record RateQuizCommand : ICommand<QuizRatingDto>
{
    public required Guid QuizId { get; init; }
    public required int Stars { get; init; }
}

internal sealed class RateQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<RateQuizCommand, QuizRatingDto>
{
    private const int MinRatingsForAverage = 3;

    public async Task<Result<QuizRatingDto>> Handle(RateQuizCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<QuizRatingDto>(UserErrors.NotAuthorized);
        }

        if (command.Stars is < 1 or > 5)
        {
            return Result.Failure<QuizRatingDto>(QuizRatingErrors.InvalidStars);
        }

        var quiz = await context.Quizzes
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizRatingDto>(QuizErrors.NotFound);
        }

        if (quiz.PublicationStatus != PublicationStatus.Approved)
        {
            return Result.Failure<QuizRatingDto>(QuizRatingErrors.QuizNotPublic);
        }

        if (quiz.OwnerId == currentUser.UserId)
        {
            return Result.Failure<QuizRatingDto>(QuizRatingErrors.CannotRateOwn);
        }

        var existing = await context.QuizRatings
            .FirstOrDefaultAsync(r => r.QuizId == command.QuizId && r.UserId == currentUser.UserId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            context.QuizRatings.Add(new QuizRating
            {
                QuizId = command.QuizId,
                UserId = currentUser.UserId.Value,
                Stars = command.Stars
            });
        }
        else
        {
            existing.Stars = command.Stars;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Invalidate the per-quiz cache and the public quizzes list (TopRated sort would
        // otherwise return stale order).
        cacheInvalidation.InvalidateQuiz(command.QuizId);
        cacheInvalidation.InvalidatePublicQuizzes();

        var ratings = await context.QuizRatings
            .Where(r => r.QuizId == command.QuizId)
            .Select(r => r.Stars)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new QuizRatingDto
        {
            Average = ratings.Count >= MinRatingsForAverage ? ratings.Average() : null,
            Count = ratings.Count,
            MyStars = command.Stars
        };
    }
}
