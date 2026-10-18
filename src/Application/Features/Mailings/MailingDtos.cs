namespace Application.Features.Mailings;

public sealed record MailingCountsDto
{
    public int Total { get; init; }
    public int Pending { get; init; }
    public int Sent { get; init; }
    public int Failed { get; init; }
    public int Skipped { get; init; }
    public int BonusGranted { get; init; }
}

public sealed record MailingSummaryDto
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Subject { get; init; }
    public required string Status { get; init; }
    public required string Audience { get; init; }
    public required bool GrantBonusCredit { get; init; }
    public required DateTimeOffset CreatedOnUtc { get; init; }
    public required DateTimeOffset UpdatedOnUtc { get; init; }
    public DateTimeOffset? StartedOnUtc { get; init; }
    public DateTimeOffset? CompletedOnUtc { get; init; }
    public DateTimeOffset? CancelledOnUtc { get; init; }
    public required MailingCountsDto Counts { get; init; }
}

public sealed record MailingFailureDto
{
    public required Guid RecipientId { get; init; }
    public required string Email { get; init; }
    public string? Error { get; init; }
    public required int Attempts { get; init; }
}

public sealed record MailingDetailDto
{
    public required MailingSummaryDto Summary { get; init; }
    public required string Preheader { get; init; }
    public required string Body { get; init; }
    public string? StartedByEmail { get; init; }
    public required IReadOnlyList<MailingFailureDto> Failures { get; init; }
    public required int PerMinute { get; init; }
    public required int DailyLimit { get; init; }
    public required int SentLast24Hours { get; init; }
}

public sealed record MailingPreviewDto(string Subject, string Html);

public sealed record MailingAudienceCountDto
{
    public required int Count { get; init; }
    public required int PerMinute { get; init; }
    public required int DailyLimit { get; init; }
    public required int SentLast24Hours { get; init; }
}

public sealed record NewsSubscriptionDto
{
    public required bool Subscribed { get; init; }

    /// <summary>The address with most of the local part hidden, e.g. "ni***@gmail.com".</summary>
    public required string MaskedEmail { get; init; }
}
