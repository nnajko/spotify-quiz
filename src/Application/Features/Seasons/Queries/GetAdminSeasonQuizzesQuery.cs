using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Common;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Seasons.Queries;

/// <summary>A season's curated list, including quizzes waiting for review. Admin only.</summary>
public sealed record GetAdminSeasonQuizzesQuery(string Slug) : IQuery<IReadOnlyList<AdminSeasonQuizDto>>;

internal sealed class GetAdminSeasonQuizzesQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetAdminSeasonQuizzesQuery, IReadOnlyList<AdminSeasonQuizDto>>
{
    public async Task<Result<IReadOnlyList<AdminSeasonQuizDto>>> Handle(
        GetAdminSeasonQuizzesQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<IReadOnlyList<AdminSeasonQuizDto>>(UserErrors.NotAuthorized);
        }

        var season = SeasonCatalog.Find(query.Slug);
        if (season is null)
        {
            return Result.Failure<IReadOnlyList<AdminSeasonQuizDto>>(SeasonErrors.NotFound);
        }

        return Result.Success(await SeasonQuizList.LoadAsync(context, season.Slug, cancellationToken).ConfigureAwait(false));
    }
}

/// <summary>Loads a season's list for the admin; shared by the query and the save command.</summary>
internal static class SeasonQuizList
{
    public static async Task<IReadOnlyList<AdminSeasonQuizDto>> LoadAsync(
        IApplicationDbContext context,
        string slug,
        CancellationToken cancellationToken)
    {
        var items = await context.SeasonQuizzes
            .AsNoTracking()
            .Where(s => s.SeasonSlug == slug)
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.AddedOnUtc)
            .Select(s => new
            {
                s.QuizId,
                s.Quiz!.Title,
                s.Quiz.PublicationStatus,
                OwnerFirstName = s.Quiz.Owner != null ? s.Quiz.Owner.FirstName : null,
                OwnerLastName = s.Quiz.Owner != null ? s.Quiz.Owner.LastName : null,
                s.Quiz.CoverImageThumbUrl,
                SongCount = s.Quiz.Sections.Sum(section => section.Questions.Count),
                s.SortOrder,
                s.AddedOnUtc
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return items
            .Select(i => new AdminSeasonQuizDto
            {
                QuizId = i.QuizId,
                Title = i.Title,
                PublicationStatus = i.PublicationStatus.ToString(),
                OwnerDisplayName = i.OwnerFirstName is null ? null : $"{i.OwnerFirstName} {i.OwnerLastName}".Trim(),
                CoverImageThumbUrl = i.CoverImageThumbUrl,
                SongCount = i.SongCount,
                SortOrder = i.SortOrder,
                AddedOnUtc = i.AddedOnUtc
            })
            .ToList();
    }
}
