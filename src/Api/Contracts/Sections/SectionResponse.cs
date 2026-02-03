using Api.Contracts.Questions;

namespace Api.Contracts.Sections;

internal sealed class SectionResponse
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }

    public required List<QuestionResponse> Questions { get; init; } = [];
}