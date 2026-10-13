using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Moderation.Queries;

/// <summary>
/// The most recent automated review of each of the given quizzes. Admin only (enforced at the endpoint).
/// </summary>
public sealed record GetLatestModerationReviewsQuery : IQuery<IReadOnlyList<QuizModerationReviewDto>>
{
    public const int MaxQuizIds = 100;

    public required IReadOnlyList<Guid> QuizIds { get; init; }
}

internal sealed class GetLatestModerationReviewsQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetLatestModerationReviewsQuery, IReadOnlyList<QuizModerationReviewDto>>
{
    public async Task<Result<IReadOnlyList<QuizModerationReviewDto>>> Handle(
        GetLatestModerationReviewsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.QuizIds.Count > GetLatestModerationReviewsQuery.MaxQuizIds)
        {
            return Result.Failure<IReadOnlyList<QuizModerationReviewDto>>(ModerationErrors.TooManyQuizIds);
        }

        if (query.QuizIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<QuizModerationReviewDto>>([]);
        }

        var ids = query.QuizIds.Distinct().ToList();
        var reviews = await context.QuizModerationReviews
            .AsNoTracking()
            .Where(r => ids.Contains(r.QuizId))
            .OrderByDescending(r => r.Created)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<QuizModerationReviewDto> latest = reviews
            .GroupBy(r => r.QuizId)
            .Select(g => ModerationReviewMapper.ToDto(g.First()))
            .ToList();

        return Result.Success(latest);
    }
}
