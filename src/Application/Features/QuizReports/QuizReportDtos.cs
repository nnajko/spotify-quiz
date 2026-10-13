namespace Application.Features.QuizReports;

/// <summary>
/// Open reports for one quiz, grouped per question (QuestionId null = the whole quiz).
/// Shown to the quiz owner and admins in the editor.
/// </summary>
public sealed record QuizReportSummaryDto
{
    public required Guid QuizId { get; init; }
    public required int OpenCount { get; init; }
    public required IReadOnlyList<QuestionReportGroupDto> Groups { get; init; }
}

public sealed record QuestionReportGroupDto
{
    public Guid? QuestionId { get; init; }
    public required int Count { get; init; }

    /// <summary>
    /// Open report count per reason, keyed by the reason name (e.g. "FactuallyWrong").
    /// </summary>
    public required IReadOnlyDictionary<string, int> Reasons { get; init; }

    public required IReadOnlyList<ReportCommentDto> Comments { get; init; }
}

public sealed record ReportCommentDto
{
    public required string Reason { get; init; }
    public required string Comment { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
}

public sealed record AdminQuizReportDto
{
    public required Guid Id { get; init; }
    public required Guid QuizId { get; init; }
    public required string QuizTitle { get; init; }
    public required string QuizPublicationStatus { get; init; }
    public Guid? QuestionId { get; init; }
    public string? QuestionText { get; init; }
    public string? QuestionAnswer { get; init; }
    public string? SongTitle { get; init; }
    public string? SongArtist { get; init; }
    public required string Reason { get; init; }
    public string? Comment { get; init; }
    public required string Status { get; init; }
    public required bool ReportedByLoggedInUser { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ResolvedAt { get; init; }
}

public sealed record AdminQuizReportsResponse
{
    public required IReadOnlyList<AdminQuizReportDto> Items { get; init; }
    public required int TotalCount { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalPages { get; init; }
    public required bool HasNextPage { get; init; }
    public required bool HasPreviousPage { get; init; }
}

public sealed record OpenReportCountDto
{
    public required int Count { get; init; }
}

public sealed record ResolvedReportsDto
{
    public required int Resolved { get; init; }
}
