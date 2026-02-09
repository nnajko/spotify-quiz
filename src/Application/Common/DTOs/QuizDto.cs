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
    /// The ID of the quiz owner. Null for system quizzes.
    /// </summary>
    public Guid? OwnerId { get; init; }
}