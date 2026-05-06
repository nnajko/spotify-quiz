using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Banners.Queries;

public sealed record GetBannersQuery : IQuery<IReadOnlyList<BannerDto>>;

internal sealed class GetBannersQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetBannersQuery, IReadOnlyList<BannerDto>>
{
    public async Task<Result<IReadOnlyList<BannerDto>>> Handle(GetBannersQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<IReadOnlyList<BannerDto>>(UserErrors.NotAuthorized);
        }

        var banners = await context.Banners
            .AsNoTracking()
            .OrderByDescending(b => b.IsActive)
            .ThenByDescending(b => b.Created)
            .Select(b => new BannerDto
            {
                Id = b.Id,
                Text = b.Text,
                IsActive = b.IsActive,
                Created = b.Created,
                LinkUrl = b.LinkUrl,
                LinkLabel = b.LinkLabel
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return banners;
    }
}
