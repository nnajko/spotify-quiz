using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Collections.Queries;

/// <summary>
/// Public list of featured collections (active tags marked as collections), in display order.
/// </summary>
public sealed record GetCollectionsQuery : IQuery<IReadOnlyList<CollectionDto>>;

internal sealed class GetCollectionsQueryHandler(
    IApplicationDbContext context,
    ICacheService cacheService
) : IQueryHandler<GetCollectionsQuery, IReadOnlyList<CollectionDto>>
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<Result<IReadOnlyList<CollectionDto>>> Handle(
        GetCollectionsQuery query,
        CancellationToken cancellationToken = default)
    {
        var cached = cacheService.GetValue<List<CollectionDto>>(CollectionCacheKeys.List);
        if (cached is not null)
        {
            return cached;
        }

        var collections = await context.Tags
            .AsNoTracking()
            .Where(t => t.IsActive && t.IsCollection)
            .OrderBy(t => t.CollectionSortOrder)
            .ThenBy(t => t.Name)
            .Select(t => new CollectionDto
            {
                TagId = t.Id,
                Slug = t.Slug,
                TitleSv = t.CollectionTitleSv ?? t.Name,
                TitleEn = t.CollectionTitleEn ?? t.Name,
                IntroSv = t.CollectionIntroSv ?? string.Empty,
                IntroEn = t.CollectionIntroEn ?? string.Empty,
                SortOrder = t.CollectionSortOrder,
                QuizCount = t.Quizzes.Count(q => q.PublicationStatus == PublicationStatus.Approved)
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        cacheService.SetValue(CollectionCacheKeys.List, collections, CacheDuration);
        return collections;
    }
}
