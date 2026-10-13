using Domain.Common;
using Domain.Enums;

namespace Domain.Entities;

/// <summary>
/// One automated review of a quiz. Every review is kept so admins can audit the AI and compare it with their own decisions.
/// </summary>
public class QuizModerationReview : BaseAuditableEntity
{
    public Guid QuizId { get; init; }

    public Quiz? Quiz { get; init; }

    /// <summary>
    /// SHA-256 of the reviewed quiz text. Used to detect that the quiz changed while it was being reviewed.
    /// </summary>
    public required string ContentHash { get; init; }

    /// <summary>
    /// The moderation mode that was active when the review ran.
    /// </summary>
    public ModerationMode Mode { get; init; }

    public bool DeterministicChecksPassed { get; init; }

    /// <summary>
    /// JSON array of failed deterministic checks.
    /// </summary>
    public required string DeterministicIssuesJson { get; init; }

    /// <summary>
    /// JSON array of word-list hits (term, field, snippet).
    /// </summary>
    public required string WordListHitsJson { get; init; }

    public int WordListHitCount { get; init; }

    /// <summary>
    /// The AI's decision, or null when the AI call failed.
    /// </summary>
    public ModerationDecision? AiDecision { get; init; }

    public double? AiConfidence { get; init; }

    /// <summary>
    /// JSON array of the categories the AI flagged.
    /// </summary>
    public required string AiCategoriesJson { get; init; }

    /// <summary>
    /// JSON array of the fields the AI pointed to.
    /// </summary>
    public required string AiOffendingFieldsJson { get; init; }

    public string? AiReasonForAdmin { get; init; }

    public string? AiFeedbackForUser { get; init; }

    /// <summary>
    /// Why the AI step failed, if it did.
    /// </summary>
    public string? AiError { get; init; }

    public string? ModelName { get; init; }

    public int DurationMs { get; init; }

    /// <summary>
    /// The combined decision after deterministic checks, word list and AI.
    /// </summary>
    public ModerationDecision FinalDecision { get; init; }

    /// <summary>
    /// What the review actually did to the quiz.
    /// </summary>
    public ModerationAction AppliedAction { get; set; }
}
