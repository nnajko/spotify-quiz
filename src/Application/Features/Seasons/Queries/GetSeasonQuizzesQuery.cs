using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Features.Quizzes.Queries;

using Domain.Common;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Seasons.Queries;

/// <summary>Published quizzes curated for a season page, in the admin's order.</summary>
public sealed record GetSeasonQuizzesQuery(string Slug) : IQuery<IReadOnlyList<PublicQuizSummaryDto>>;

internal sealed class GetSeasonQuizzesQueryHandler(IApplicationDbContext context, ICacheService cacheService)
    : IQueryHandler<GetSeasonQuizzesQuery, IReadOnlyList<PublicQuizSummaryDto>>
{
    // Invalidated when the list is saved and when a quiz is approved, unpublished, edited or deleted.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    public async Task<Result<IReadOnlyList<PublicQuizSummaryDto>>> Handle(
        GetSeasonQuizzesQuery query,
        CancellationToken cancellationToken = default)
    {
        var season = SeasonCatalog.Find(query.Slug);
        if (season is null)
        {
            return Result.Failure<IReadOnlyList<PublicQuizSummaryDto>>(SeasonErrors.NotFound);
        }

        var cacheKey = CacheKeys.SeasonQuizzes(season.Slug);
        var cached = cacheService.GetValue<List<PublicQuizSummaryDto>>(cacheKey);
        if (cached is not null)
        {
            return cached;
        }

        var quizzes = await context.SeasonQuizzes
            .AsNoTracking()
            .Where(s => s.SeasonSlug == season.Slug && s.Quiz!.PublicationStatus == PublicationStatus.Approved)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.AddedOnUtc)
            .Select(s => s.Quiz!)
            .Select(PublicQuizSummaryProjection.ToSummary)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        cacheService.SetValue(cacheKey, quizzes, CacheDuration);
        return quizzes;
    }
}
