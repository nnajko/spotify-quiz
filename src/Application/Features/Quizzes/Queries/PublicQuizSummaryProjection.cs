using System.Linq.Expressions;

using Domain.Entities;

namespace Application.Features.Quizzes.Queries;

/// <summary>
/// The projection used by every public quiz list (explore, season pages), so cards look the
/// same everywhere.
/// </summary>
public static class PublicQuizSummaryProjection
{
    public const string SystemQuizCreatorName = "Quizlas";

    /// <summary>Votes needed before an average rating is shown.</summary>
    public const int MinRatingsForAverage = 3;

    public static Expression<Func<Quiz, PublicQuizSummaryDto>> ToSummary { get; } = q => new PublicQuizSummaryDto
    {
        Id = q.Id,
        Title = q.Title,
        Description = q.Description,
        SectionCount = q.Sections.Count,
        QuestionCount = q.Sections.Sum(s => s.Questions.Count + s.TriviaQuestions.Count),
        Kind = q.Kind.ToString(),
        CreatedAt = q.Created,
        PublishedAt = q.ReviewedAt,
        CreatorName = q.Owner != null
            ? $"{q.Owner.FirstName} {q.Owner.LastName}"
            : SystemQuizCreatorName,
        CreatorUsername = q.Owner != null ? q.Owner.Username : null,
        CoverImageUrl = q.CoverImageUrl,
        CoverImageThumbUrl = q.CoverImageThumbUrl,
        CoverImageAuthor = q.CoverImageAuthor,
        CoverImageAuthorUrl = q.CoverImageAuthorUrl,
        RatingCount = q.RatingCount,
        RatingAverage = q.RatingCount >= MinRatingsForAverage ? q.RatingAverage : null,
        FavoriteCount = q.Favorites.Count
    };
}
