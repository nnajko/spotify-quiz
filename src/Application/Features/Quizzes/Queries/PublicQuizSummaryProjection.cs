using System.Linq.Expressions;

using Domain.Entities;
using Domain.Enums;

namespace Application.Features.Quizzes.Queries;

/// <summary>
/// The projection used by every public quiz list (explore, season pages), so cards look the
/// same everywhere.
/// </summary>
/// <remarks>
/// Public attribution rule, used by every query that shows a quiz's creator to others: quizzes
/// without an owner and quizzes owned by an admin account are credited to Quizlas, with no
/// profile link. Ownership itself (editing, "Mina quiz") is unaffected.
/// </remarks>
public static class PublicQuizSummaryProjection
{
    public const string SystemQuizCreatorName = "Quizlas";

    /// <summary>Whether a quiz owned by a user with this role shows that user as its public creator.</summary>
    public static bool ShowsOwnerPublicly(UserRole ownerRole) => ownerRole != UserRole.Admin;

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
        // Same rule as ShowsOwnerPublicly, written inline so EF can translate it
        CreatorName = q.Owner != null && q.Owner.Role != UserRole.Admin
            ? $"{q.Owner.FirstName} {q.Owner.LastName}"
            : SystemQuizCreatorName,
        CreatorUsername = q.Owner != null && q.Owner.Role != UserRole.Admin ? q.Owner.Username : null,
        CoverImageUrl = q.CoverImageUrl,
        CoverImageThumbUrl = q.CoverImageThumbUrl,
        CoverImageAuthor = q.CoverImageAuthor,
        CoverImageAuthorUrl = q.CoverImageAuthorUrl,
        RatingCount = q.RatingCount,
        RatingAverage = q.RatingCount >= MinRatingsForAverage ? q.RatingAverage : null,
        FavoriteCount = q.Favorites.Count
    };
}
