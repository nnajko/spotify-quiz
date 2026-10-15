using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Common;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Seasons.Queries;

/// <summary>All seasons with how many quizzes each has. Admin only.</summary>
public sealed record GetAdminSeasonsQuery : IQuery<IReadOnlyList<AdminSeasonDto>>;

internal sealed class GetAdminSeasonsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetAdminSeasonsQuery, IReadOnlyList<AdminSeasonDto>>
{
    public async Task<Result<IReadOnlyList<AdminSeasonDto>>> Handle(
        GetAdminSeasonsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<IReadOnlyList<AdminSeasonDto>>(UserErrors.NotAuthorized);
        }

        var counts = await context.SeasonQuizzes
            .AsNoTracking()
            .GroupBy(s => s.SeasonSlug)
            .Select(g => new
            {
                Slug = g.Key,
                Total = g.Count(),
                Published = g.Count(s => s.Quiz!.PublicationStatus == PublicationStatus.Approved)
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return SeasonCatalog.All
            .Select(season =>
            {
                var count = counts.FirstOrDefault(c => c.Slug == season.Slug);
                return new AdminSeasonDto
                {
                    Slug = season.Slug,
                    Name = season.Name,
                    QuizCount = count?.Total ?? 0,
                    PublishedCount = count?.Published ?? 0
                };
            })
            .ToList();
    }
}
