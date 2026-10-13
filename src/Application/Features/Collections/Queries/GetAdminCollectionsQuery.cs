using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Collections.Queries;

/// <summary>
/// Admin: every tag with its collection settings, so any tag can be turned into a collection.
/// </summary>
public sealed record GetAdminCollectionsQuery : IQuery<IReadOnlyList<AdminCollectionDto>>;

internal sealed class GetAdminCollectionsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetAdminCollectionsQuery, IReadOnlyList<AdminCollectionDto>>
{
    public async Task<Result<IReadOnlyList<AdminCollectionDto>>> Handle(
        GetAdminCollectionsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<IReadOnlyList<AdminCollectionDto>>(UserErrors.NotAuthorized);
        }

        var tags = await context.Tags
            .AsNoTracking()
            .OrderByDescending(t => t.IsCollection)
            .ThenBy(t => t.CollectionSortOrder)
            .ThenBy(t => t.Name)
            .Select(t => new AdminCollectionDto
            {
                TagId = t.Id,
                Slug = t.Slug,
                Name = t.Name,
                IsActive = t.IsActive,
                IsCollection = t.IsCollection,
                TitleSv = t.CollectionTitleSv,
                TitleEn = t.CollectionTitleEn,
                IntroSv = t.CollectionIntroSv,
                IntroEn = t.CollectionIntroEn,
                SortOrder = t.CollectionSortOrder,
                QuizCount = t.Quizzes.Count(q => q.PublicationStatus == PublicationStatus.Approved)
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return tags;
    }
}
