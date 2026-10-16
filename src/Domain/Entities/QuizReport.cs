using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

/// <summary>
/// A player's report that a quiz, or one of its questions, is wrong or inappropriate.
/// No IP address is stored; anonymous reports only carry the reason and comment.
/// </summary>
public class QuizReport : BaseEntity
{
    public const int MaxCommentLength = 500;

    public required Guid QuizId { get; init; }

    public Quiz? Quiz { get; init; }

    /// <summary>
    /// The reported question, or null when the whole quiz is reported.
    /// </summary>
    public Guid? QuestionId { get; set; }

    public Question? Question { get; init; }

    /// <summary>The reported trivia question (trivia quizzes have no song questions).</summary>
    public Guid? TriviaQuestionId { get; set; }

    public TriviaQuestion? TriviaQuestion { get; init; }

    public required QuizReportReason Reason { get; init; }

    public string? Comment { get; init; }

    /// <summary>
    /// The logged-in reporter, or null for anonymous reports (and after the user is deleted).
    /// </summary>
    public Guid? ReporterUserId { get; set; }

    public User? ReporterUser { get; init; }

    public QuizReportStatus Status { get; set; } = QuizReportStatus.Open;

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? ResolvedAt { get; set; }

    public Guid? ResolvedById { get; set; }

    public void Close(QuizReportStatus status, Guid resolvedBy, DateTimeOffset now)
    {
        Status = status;
        ResolvedAt = now;
        ResolvedById = resolvedBy;
    }
}
