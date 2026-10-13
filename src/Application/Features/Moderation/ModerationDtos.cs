namespace Application.Features.Moderation;

/// <summary>
/// One automated review of a quiz, for the admin moderation UI.
/// </summary>
public sealed record QuizModerationReviewDto
{
    public required Guid Id { get; init; }
    public required Guid QuizId { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public required string Mode { get; init; }
    public required bool DeterministicChecksPassed { get; init; }
    public required IReadOnlyList<string> DeterministicIssues { get; init; }
    public required IReadOnlyList<ModerationWordListHitDto> WordListHits { get; init; }
    public string? AiDecision { get; init; }
    public double? AiConfidence { get; init; }
    public required IReadOnlyList<string> AiCategories { get; init; }
    public required IReadOnlyList<string> AiOffendingFields { get; init; }
    public string? AiReasonForAdmin { get; init; }
    public string? AiFeedbackForUser { get; init; }
    public string? AiError { get; init; }
    public string? ModelName { get; init; }
    public required int DurationMs { get; init; }
    public required string FinalDecision { get; init; }
    public required string AppliedAction { get; init; }
}

/// <summary>
/// A word-list match, as stored on a review.
/// </summary>
public sealed record ModerationWordListHitDto
{
    public required string Term { get; init; }
    public required string Category { get; init; }
    public required string Field { get; init; }
    public required string Snippet { get; init; }
    public required string Matched { get; init; }
    public required bool InSongMetadata { get; init; }
}

/// <summary>
/// An admin-managed deny or allow term.
/// </summary>
public sealed record ModerationTermDto
{
    public required Guid Id { get; init; }
    public required string Term { get; init; }
    public required string Kind { get; init; }
    public string? Note { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// Moderation settings plus a comparison of the automated decisions with the admins' own decisions.
/// </summary>
public sealed record ModerationOverviewDto
{
    public required string Mode { get; init; }
    public required double AutoApproveMinConfidence { get; init; }
    public required string ModelName { get; init; }
    public required int BuiltInDenyTermCount { get; init; }
    public required int CustomDenyTermCount { get; init; }
    public required int CustomAllowTermCount { get; init; }
    public required int Days { get; init; }
    public required int ReviewsInPeriod { get; init; }
    public required int WouldApprove { get; init; }
    public required int WouldRequestChanges { get; init; }
    public required int WouldLeaveForHuman { get; init; }
    public required int Compared { get; init; }
    public required int Agreements { get; init; }
    public required int Disagreements { get; init; }
    public required int DeferredToHuman { get; init; }

    /// <summary>Agreements / (agreements + disagreements); null when nothing could be compared yet.</summary>
    public double? AgreementRate { get; init; }

    public required IReadOnlyList<ModerationDisagreementDto> DisagreementList { get; init; }
}

/// <summary>
/// A quiz where the automated decision differed from the admin's decision.
/// </summary>
public sealed record ModerationDisagreementDto
{
    public required Guid QuizId { get; init; }
    public required string QuizTitle { get; init; }
    public required string AiDecision { get; init; }
    public double? AiConfidence { get; init; }
    public required IReadOnlyList<string> AiCategories { get; init; }
    public string? AiReasonForAdmin { get; init; }
    public required int WordListHitCount { get; init; }
    public required string HumanDecision { get; init; }
    public required DateTimeOffset ReviewedAt { get; init; }
}
