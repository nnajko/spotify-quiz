using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.QuizRatings.Queries;

/// <summary>
/// Returns the aggregated rating for a quiz plus, when authenticated, the current user's
/// own star value. Used by the public quiz detail page to render the star widget.
/// </summary>
public sealed record GetQuizRatingQuery : IQuery<QuizRatingDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class GetQuizRatingQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetQuizRatingQuery, QuizRatingDto>
{
    private const int MinRatingsForAverage = 3;

    public async Task<Result<QuizRatingDto>> Handle(GetQuizRatingQuery query, CancellationToken cancellationToken = default)
    {
        // The aggregate is denormalized on the quiz (kept up to date by the rate/unrate commands),
        // so only the caller's own rating needs a lookup.
        var aggregate = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == query.QuizId)
            .Select(q => new { q.RatingCount, q.RatingAverage })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        int? myStars = null;
        if (currentUser.UserId is { } uid)
        {
            myStars = await context.QuizRatings
                .AsNoTracking()
                .Where(r => r.QuizId == query.QuizId && r.UserId == uid)
                .Select(r => (int?)r.Stars)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        var count = aggregate?.RatingCount ?? 0;
        return new QuizRatingDto
        {
            Average = count >= MinRatingsForAverage ? aggregate!.RatingAverage : null,
            Count = count,
            MyStars = myStars
        };
    }
}
