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
        var ratings = await context.QuizRatings
            .Where(r => r.QuizId == query.QuizId)
            .Select(r => new { r.UserId, r.Stars })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var myStars = currentUser.UserId is { } uid
            ? ratings.FirstOrDefault(r => r.UserId == uid)?.Stars
            : null;

        return new QuizRatingDto
        {
            Average = ratings.Count >= MinRatingsForAverage ? ratings.Average(r => r.Stars) : null,
            Count = ratings.Count,
            MyStars = myStars
        };
    }
}
