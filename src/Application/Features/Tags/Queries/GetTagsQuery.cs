using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Tags.Queries;

public sealed record GetTagsQuery : IQuery<IReadOnlyList<TagDto>>
{
    /// <summary>If true, returns all tags including inactive (admin-only); otherwise active only.</summary>
    public bool IncludeInactive { get; init; }
}

internal sealed class GetTagsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetTagsQuery, IReadOnlyList<TagDto>>
{
    public async Task<Result<IReadOnlyList<TagDto>>> Handle(GetTagsQuery query, CancellationToken cancellationToken = default)
    {
        // Only admins can see inactive tags. Anonymous and regular users are clamped to active-only.
        var includeInactive = query.IncludeInactive && currentUser.IsAdmin;

        var tags = await context.Tags
            .AsNoTracking()
            .Where(t => includeInactive || t.IsActive)
            .OrderBy(t => t.Name)
            .Select(t => new TagDto
            {
                Id = t.Id,
                Slug = t.Slug,
                Name = t.Name,
                IsActive = t.IsActive
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return tags;
    }
}
