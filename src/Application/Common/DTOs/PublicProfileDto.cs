namespace Application.Common.DTOs;

public sealed record PublicProfileDto
{
    public required string Username { get; init; }
    public required string DisplayName { get; init; }
    public required int QuizCount { get; init; }
    public required IReadOnlyList<PublicQuizSummaryListItemDto> Quizzes { get; init; }
}

public sealed record PublicQuizSummaryListItemDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required int SectionCount { get; init; }
    public required int QuestionCount { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public string? CoverImageUrl { get; init; }
    public string? CoverImageThumbUrl { get; init; }
    public string? CoverImageAuthor { get; init; }
    public string? CoverImageAuthorUrl { get; init; }
    public IReadOnlyList<TagDto> Tags { get; init; } = [];
}
