namespace Application.Common.DTOs;

public sealed record QuizDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }
    public required IReadOnlyList<SectionDto> Sections { get; init; }
}
