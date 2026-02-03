using Api.Contracts.Sections;

namespace Api.Contracts.Quizzes;

internal sealed class QuizResponse
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }
    
    public required List<SectionResponse> Sections { get; init; } = [];
}