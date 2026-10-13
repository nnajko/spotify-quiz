using Domain.Enums;

using SharedKernel;

namespace Application.Common.Interfaces;

/// <summary>
/// AI review of a quiz's text for hate, harassment, sexual content, spam and similar problems.
/// </summary>
public interface IQuizModerationAi
{
    /// <summary>
    /// Reviews the quiz. Returns a failure (never a guess) when the AI can't be reached or its answer can't be parsed.
    /// </summary>
    Task<Result<ModerationAiVerdict>> ReviewAsync(ModerationAiRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// What the AI is asked to review. All text is untrusted user content.
/// </summary>
public sealed record ModerationAiRequest
{
    /// <summary>Quiz fields as (field name, text).</summary>
    public required IReadOnlyList<KeyValuePair<string, string>> Fields { get; init; }

    /// <summary>Songs linked to questions as (question field prefix, "Artist – Title").</summary>
    public required IReadOnlyList<KeyValuePair<string, string>> Songs { get; init; }

    /// <summary>Word-list matches found before the AI call, given as hints.</summary>
    public required IReadOnlyList<string> WordListHints { get; init; }

    /// <summary>Language for the owner-facing feedback ("sv" or "en").</summary>
    public required string OwnerLanguage { get; init; }
}

/// <summary>
/// The AI's structured verdict.
/// </summary>
public sealed record ModerationAiVerdict
{
    public required ModerationDecision Decision { get; init; }
    public required double Confidence { get; init; }
    public required IReadOnlyList<string> Categories { get; init; }
    public required IReadOnlyList<string> OffendingFields { get; init; }
    public required string ReasonForAdmin { get; init; }
    public required string FeedbackForUser { get; init; }
    public required string ModelName { get; init; }
}
