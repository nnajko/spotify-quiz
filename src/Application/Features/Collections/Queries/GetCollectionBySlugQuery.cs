using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Collections.Queries;

/// <summary>
/// Gets one featured collection by its slug. Inactive tags and tags that aren't collections are
/// treated as not found, so their pages 404.
/// </summary>
public sealed record GetCollectionBySlugQuery(string Slug) : IQuery<CollectionDto>;

internal sealed class GetCollectionBySlugQueryHandler(
    IApplicationDbContext context,
    ICacheService cacheService
) : IQueryHandler<GetCollectionBySlugQuery, CollectionDto>
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Slugs are stored lowercase")]
    public async Task<Result<CollectionDto>> Handle(
        GetCollectionBySlugQuery query,
        CancellationToken cancellationToken = default)
    {
        var slug = (query.Slug ?? string.Empty).Trim().ToLowerInvariant();
        if (slug.Length is 0 or > 50)
        {
            return Result.Failure<CollectionDto>(CollectionErrors.NotFound);
        }

        // Only cache hits for known collections; unknown slugs aren't cached so arbitrary
        // URLs can't grow the cache.
        var cacheKey = CollectionCacheKeys.BySlug(slug);
        var cached = cacheService.GetValue<CollectionDto>(cacheKey);
        if (cached is not null)
        {
            return cached;
        }

        var collection = await context.Tags
            .AsNoTracking()
            .Where(t => t.Slug == slug && t.IsActive && t.IsCollection)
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
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (collection is null)
        {
            return Result.Failure<CollectionDto>(CollectionErrors.NotFound);
        }

        cacheService.SetValue(cacheKey, collection, CacheDuration);
        return collection;
    }
}
