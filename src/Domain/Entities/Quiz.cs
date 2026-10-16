using System.Collections.ObjectModel;

using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

public class Quiz : BaseAuditableEntity
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }

    /// <summary>
    /// The publication status of the quiz (Draft, PendingApproval, Approved, Rejected).
    /// </summary>
    public PublicationStatus PublicationStatus { get; set; } = PublicationStatus.Draft;

    /// <summary>
    /// The reason for rejection, if the quiz was rejected by an admin.
    /// </summary>
    public string? RejectionReason { get; set; }

    /// <summary>
    /// When the quiz was reviewed (approved or rejected) by an admin.
    /// </summary>
    public DateTimeOffset? ReviewedAt { get; set; }

    /// <summary>
    /// The admin who reviewed (approved or rejected) the quiz.
    /// </summary>
    public Guid? ReviewedById { get; set; }

    /// <summary>
    /// Feedback from automated moderation when it sent the quiz back to draft. Shown to the owner in the editor.
    /// </summary>
    public string? ModerationFeedback { get; set; }

    /// <summary>
    /// Navigation property to the admin who reviewed this quiz.
    /// </summary>
    public User? ReviewedBy { get; init; }

    /// <summary>
    /// The user who owns this quiz. Null for system quizzes.
    /// </summary>
    public Guid? OwnerId { get; init; }

    /// <summary>
    /// Navigation property to the owner user.
    /// </summary>
    public User? Owner { get; init; }

    public Collection<Section> Sections { get; init; } = [];

    /// <summary>1–5 star ratings submitted by users. One row per (quiz, user).</summary>
    public Collection<QuizRating> Ratings { get; init; } = [];

    /// <summary>
    /// Denormalized: total number of ratings on this quiz. Updated by the rate/unrate
    /// commands. Lets <c>/explore</c> sort and paginate without correlated subqueries.
    /// </summary>
    public int RatingCount { get; set; }

    /// <summary>
    /// Denormalized: average star value across all ratings, or null when no ratings exist.
    /// Mirrors what <c>QuizRatings.Average(Stars)</c> would compute. Maintained by the
    /// rate/unrate commands.
    /// </summary>
    public double? RatingAverage { get; set; }

    /// <summary>Users who have bookmarked this quiz. One row per (quiz, user).</summary>
    public Collection<QuizFavorite> Favorites { get; init; } = [];

    /// <summary>
    /// Count of single-question regenerations the owner has used on this quiz.
    /// Capped to prevent abuse of the free regeneration feature.
    /// </summary>
    public int RegenerationsUsed { get; set; }

    /// <summary>
    /// Cover image URL from Unsplash (regular size, ~1080px).
    /// </summary>
    public string? CoverImageUrl { get; set; }

    /// <summary>
    /// Cover image thumbnail URL from Unsplash (small size, ~400px).
    /// </summary>
    public string? CoverImageThumbUrl { get; set; }

    /// <summary>
    /// Name of the Unsplash photographer (for required attribution).
    /// </summary>
    public string? CoverImageAuthor { get; set; }

    /// <summary>
    /// URL to the Unsplash photographer's profile (for required attribution).
    /// </summary>
    public string? CoverImageAuthorUrl { get; set; }

    /// <summary>
    /// AI-generated English keywords for cover image search (comma-separated).
    /// Used by Unsplash image search for better results than the (often Swedish) title.
    /// </summary>
    public string? CoverImageSearchKeywords { get; set; }

    /// <summary>
    /// The quiz this one was remixed (copied) from, or null for original quizzes.
    /// Set to null if the original is deleted.
    /// </summary>
    public Guid? OriginalQuizId { get; init; }

    /// <summary>Navigation property to the quiz this one was remixed from.</summary>
    public Quiz? OriginalQuiz { get; init; }

    /// <summary>Denormalized: number of times this quiz has been remixed.</summary>
    public int RemixCount { get; set; }

    /// <summary>
    /// The question style chosen when the quiz was generated. Also used when a single question
    /// is regenerated so the new question matches the rest of the quiz.
    /// </summary>
    public QuizStyle Style { get; init; } = QuizStyle.Classic;

    /// <summary>
    /// Comma-separated Spotify playlist ids the quiz was generated from, used to swap in another
    /// song from the same playlists. Null for quizzes created before this was stored.
    /// </summary>
    public string? SourcePlaylistIds { get; init; }

    /// <summary>Max length of <see cref="SourcePlaylistIds"/> (three 22-character ids plus separators).</summary>
    public const int SourcePlaylistIdsMaxLength = 100;

    /// <summary>Season slug the quiz was generated for (see <see cref="Common.SeasonCatalog"/>), if any.</summary>
    public string? Theme { get; init; }

    /// <summary>
    /// Extra prompt instructions an admin gave when generating the quiz from the backoffice. Kept
    /// so it's visible which prompt produced which quiz.
    /// </summary>
    public string? GenerationGuidance { get; init; }

    /// <summary>Max length of <see cref="GenerationGuidance"/>.</summary>
    public const int GenerationGuidanceMaxLength = 1000;

    /// <summary>Music quiz (songs) or trivia quiz (multiple-choice questions from a topic).</summary>
    public QuizKind Kind { get; init; } = QuizKind.Music;

    /// <summary>The topic a trivia quiz was generated from. Null for music quizzes.</summary>
    public string? Topic { get; init; }

    /// <summary>Max length of <see cref="Topic"/>.</summary>
    public const int TopicMaxLength = 200;

    /// <summary>
    /// A party started straight from a playlist: songs only, no AI questions, free. Played in
    /// party mode (multiple choice), never listed publicly and can't be submitted for review.
    /// </summary>
    public bool IsPartyOnly { get; init; }

    /// <summary>
    /// Whether this quiz is publicly visible (derived from PublicationStatus).
    /// </summary>
    public bool IsPublic => PublicationStatus == PublicationStatus.Approved;
}