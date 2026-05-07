using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Quizzes.Queries;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizFavorites.Queries;

/// <summary>Returns the current user's favorited quizzes as a paginated list of public summaries.</summary>
public sealed record GetMyFavoritesQuery(int Page = 1, int PageSize = 12) : IQuery<PublicQuizzesResponse>;

internal sealed class GetMyFavoritesQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetMyFavoritesQuery, PublicQuizzesResponse>
{
    private const string SystemQuizCreatorName = "Quizlas";
    private const int MinRatingsForAverage = 3;

    public async Task<Result<PublicQuizzesResponse>> Handle(GetMyFavoritesQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<PublicQuizzesResponse>(UserErrors.NotAuthorized);
        }

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);
        var uid = currentUser.UserId.Value;

        // Join through QuizFavorites for pagination, and filter to approved quizzes only —
        // a quiz the user favorited could have been unpublished by the owner.
        var baseQuery =
            from fav in context.QuizFavorites.AsNoTracking()
            join quiz in context.Quizzes.AsNoTracking()
                on fav.QuizId equals quiz.Id
            where fav.UserId == uid && quiz.PublicationStatus == PublicationStatus.Approved
            orderby fav.Created descending
            select quiz;

        var totalCount = await baseQuery.CountAsync(cancellationToken).ConfigureAwait(false);

        var quizzes = await baseQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new PublicQuizSummaryDto
            {
                Id = q.Id,
                Title = q.Title,
                Description = q.Description,
                SectionCount = q.Sections.Count,
                QuestionCount = q.Sections.Sum(s => s.Questions.Count),
                CreatedAt = q.Created,
                CreatorName = q.Owner != null
                    ? $"{q.Owner.FirstName} {q.Owner.LastName}"
                    : SystemQuizCreatorName,
                CreatorUsername = q.Owner != null ? q.Owner.Username : null,
                CoverImageUrl = q.CoverImageUrl,
                CoverImageThumbUrl = q.CoverImageThumbUrl,
                CoverImageAuthor = q.CoverImageAuthor,
                CoverImageAuthorUrl = q.CoverImageAuthorUrl,
                Tags = q.Tags
                    .OrderBy(t => t.Name)
                    .Select(t => new TagDto { Id = t.Id, Slug = t.Slug, Name = t.Name, IsActive = t.IsActive })
                    .ToList(),
                RatingCount = q.Ratings.Count,
                RatingAverage = q.Ratings.Count >= MinRatingsForAverage
                    ? q.Ratings.Average(r => (double)r.Stars)
                    : (double?)null,
                FavoriteCount = q.Favorites.Count
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PublicQuizzesResponse
        {
            Items = quizzes,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }
}
