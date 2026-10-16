namespace Application.Common.DTOs;

public sealed record QuizDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }
    public required IReadOnlyList<SectionDto> Sections { get; init; }

    /// <summary>
    /// Whether this quiz is publicly visible (derived from PublicationStatus).
    /// </summary>
    public bool IsPublic { get; init; }

    /// <summary>
    /// The publication status of the quiz.
    /// </summary>
    public required string PublicationStatus { get; init; }

    /// <summary>
    /// The reason for rejection, if the quiz was rejected.
    /// </summary>
    public string? RejectionReason { get; init; }

    /// <summary>
    /// Feedback from automated moderation when it sent the quiz back to draft.
    /// </summary>
    public string? ModerationFeedback { get; init; }

    /// <summary>
    /// The ID of the quiz owner. Null for system quizzes.
    /// </summary>
    public Guid? OwnerId { get; init; }

    /// <summary>
    /// The owner's public username. Only set when the owner has opted into a public profile
    /// by choosing a username; used for the "created by" credit linking to /u/{username}.
    /// </summary>
    public string? OwnerUsername { get; init; }

    /// <summary>
    /// The owner's display name as shown on their public profile. Only set together with
    /// <see cref="OwnerUsername"/>.
    /// </summary>
    public string? OwnerDisplayName { get; init; }

    /// <summary>
    /// True when the quiz is publicly credited to Quizlas: it has no owner, or its owner is an
    /// admin. The owner fields above are then empty.
    /// </summary>
    public bool IsByQuizlas { get; init; }

    /// <summary>
    /// When the quiz was created.
    /// </summary>
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>
    /// When the quiz was last modified.
    /// </summary>
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>
    /// Cover image URL from Unsplash (regular size, ~1080px).
    /// </summary>
    public string? CoverImageUrl { get; init; }

    /// <summary>
    /// Cover image thumbnail URL from Unsplash (small size, ~400px).
    /// </summary>
    public string? CoverImageThumbUrl { get; init; }

    /// <summary>
    /// Name of the Unsplash photographer (for required attribution).
    /// </summary>
    public string? CoverImageAuthor { get; init; }

    /// <summary>
    /// URL to the Unsplash photographer's profile (for required attribution).
    /// </summary>
    public string? CoverImageAuthorUrl { get; init; }

    /// <summary>
    /// Count of single-question regenerations the owner has consumed for this quiz.
    /// Surfaced to the editor UI to show remaining regens.
    /// </summary>
    public int RegenerationsUsed { get; init; }

    /// <summary>
    /// Server-configured cap for single-question regenerations on this quiz. Surfaced so the
    /// editor UI can render the right "X / cap" label without hardcoding the cap on the client.
    /// </summary>
    public int RegenerationCap { get; init; }

    /// <summary>Average star rating across all votes. Null when fewer than 3 votes exist (avoids "5★ from 1 vote").</summary>
    public double? RatingAverage { get; init; }

    /// <summary>Total number of star ratings on this quiz.</summary>
    public int RatingCount { get; init; }

    /// <summary>Total number of users who have favorited this quiz.</summary>
    public int FavoriteCount { get; init; }

    /// <summary>The quiz this one was remixed from, when that quiz is still public; otherwise null.</summary>
    public Guid? OriginalQuizId { get; init; }

    /// <summary>Title of the quiz this one was remixed from (only when it is still public).</summary>
    public string? OriginalQuizTitle { get; init; }

    /// <summary>Number of times this quiz has been remixed.</summary>
    public int RemixCount { get; init; }

    /// <summary>Question style the quiz was generated with: Festive, Classic or Nerdy.</summary>
    public string Style { get; init; } = nameof(Domain.Enums.QuizStyle.Classic);

    /// <summary>Whether songs can be swapped for others from the quiz's source playlists.</summary>
    public bool CanReplaceSongs { get; init; }

    /// <summary>Season slug the quiz was generated for, if any.</summary>
    public string? Theme { get; init; }

    /// <summary>Extra prompt instructions from the backoffice. Only returned to admins.</summary>
    public string? GenerationGuidance { get; init; }

    /// <summary>"Music" or "Trivia".</summary>
    public string Kind { get; init; } = nameof(Domain.Enums.QuizKind.Music);

    /// <summary>The topic a trivia quiz was generated from.</summary>
    public string? Topic { get; init; }

    /// <summary>A party started straight from a playlist: played in party mode only, never published.</summary>
    public bool IsPartyOnly { get; init; }
}