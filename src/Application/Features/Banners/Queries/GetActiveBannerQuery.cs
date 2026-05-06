using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Banners.Queries;

public sealed record GetActiveBannerQuery : IQuery<BannerDto?>;

internal sealed class GetActiveBannerQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetActiveBannerQuery, BannerDto?>
{
    public async Task<Result<BannerDto?>> Handle(GetActiveBannerQuery query, CancellationToken cancellationToken = default)
    {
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

        return Result.Success(banner);
    }
}
