namespace Application.Common.Models;

public sealed class QuizInformation
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }
    public required IReadOnlyList<SectionInformation> Sections { get; init; }
}

public sealed class SectionInformation
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required IReadOnlyList<QuestionInformation> Questions { get; init; }
}

public sealed class QuestionInformation
{
    public required string Id { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
}