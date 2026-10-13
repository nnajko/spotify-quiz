using Application.Common.Interfaces;

namespace Application.Common.DTOs;

public sealed record ReengagementCandidateDto
{
    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string Language { get; init; }

    /// <summary>
    /// When the user signed up, taken from their earliest verification token (users have no
    /// creation timestamp of their own).
    /// </summary>
    public required DateTimeOffset SignedUpOnUtc { get; init; }
}

public sealed record ReengagementPreviewDto
{
    /// <summary>
    /// Suggested start date: when the most recent user verified their email, i.e. roughly the
    /// last time verification emails were still arriving. Null if no user has ever verified.
    /// </summary>
    public required DateTimeOffset? DefaultSince { get; init; }

    public required DateTimeOffset Since { get; init; }
    public required int Count { get; init; }

    /// <summary>
    /// Unverified users with no verification token at all; their signup date is unknown, so
    /// they are never included.
    /// </summary>
    public required int ExcludedWithoutSignupDate { get; init; }

    /// <summary>
    /// Users already contacted by an earlier run (never contacted again).
    /// </summary>
    public required int AlreadyContacted { get; init; }

    public required IReadOnlyList<ReengagementCandidateDto> Sample { get; init; }
    public required EmailPreview PreviewSv { get; init; }
    public required EmailPreview PreviewEn { get; init; }
    public required int TokenValidityDays { get; init; }
    public required int BatchSize { get; init; }
    public required int BatchIntervalMinutes { get; init; }
}

public sealed record ReengagementRecipientDto
{
    public required Guid UserId { get; init; }
    public required string Email { get; init; }
    public required string Status { get; init; }
    public required int Attempts { get; init; }
    public required string? LastError { get; init; }
    public required DateTimeOffset QueuedOnUtc { get; init; }
    public required DateTimeOffset? SentOnUtc { get; init; }
    public required bool BonusCreditGranted { get; init; }
}

public sealed record ReengagementStatusDto
{
    public required int Queued { get; init; }
    public required int Sent { get; init; }
    public required int Failed { get; init; }
    public required int Skipped { get; init; }
    public required int BonusCreditsGranted { get; init; }

    /// <summary>
    /// Earliest time the next batch may start (null when nothing is queued).
    /// </summary>
    public required DateTimeOffset? NextBatchNotBeforeUtc { get; init; }

    public required int BatchSize { get; init; }
    public required int BatchIntervalMinutes { get; init; }

    /// <summary>
    /// Most recently queued recipients (capped).
    /// </summary>
    public required IReadOnlyList<ReengagementRecipientDto> Recipients { get; init; }
}

public sealed record QueueReengagementResultDto
{
    public required int Queued { get; init; }
}

public sealed record ReengagementTestEmailResultDto
{
    public required string SentTo { get; init; }
}
