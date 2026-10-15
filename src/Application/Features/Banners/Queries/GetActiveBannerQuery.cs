using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Banners.Queries;

public sealed record GetActiveBannerQuery : IQuery<BannerDto?>;

internal sealed class GetActiveBannerQueryHandler(
    IApplicationDbContext context,
    ICacheService cacheService
) : IQueryHandler<GetActiveBannerQuery, BannerDto?>
{
    // Requested on every full page load; the banner commands invalidate it.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    /// <summary>Wraps the banner so "no active banner" can be cached too.</summary>
    private sealed record CachedBanner(BannerDto? Banner);

    public async Task<Result<BannerDto?>> Handle(GetActiveBannerQuery query, CancellationToken cancellationToken = default)
    {
        if (cacheService.GetValue<CachedBanner>(CacheKeys.ActiveBanner) is { } cached)
        {
            return Result.Success(cached.Banner);
        }

        var banner = await context.Banners
            .AsNoTracking()
            .Where(b => b.IsActive)
            .Select(b => new BannerDto
            {
                Id = b.Id,
                Text = b.Text,
                IsActive = b.IsActive,
                Created = b.Created,
                LinkUrl = b.LinkUrl,
                LinkLabel = b.LinkLabel
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        cacheService.SetValue(CacheKeys.ActiveBanner, new CachedBanner(banner), CacheDuration);
        return Result.Success(banner);
    }
}
