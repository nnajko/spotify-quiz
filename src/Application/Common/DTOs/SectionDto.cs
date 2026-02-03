namespace Application.Common.DTOs;

public sealed record SectionDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required IReadOnlyList<QuestionDto> Questions { get; init; }
}
