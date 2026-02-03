namespace Application.Common.Models;

public sealed class QuizInformation
{
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string DecisiveQuestion { get; set; }
    public required string DecisiveAnswer { get; set; }
    public required List<SectionInformation> Sections { get; set; } = [];
}

public sealed class SectionInformation
{
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required List<QuestionInformation> Questions { get; set; } = [];
}

public sealed class QuestionInformation
{
    public required string Id { get; set; }
    public required string Question { get; set; }
    public required string Answer { get; set; }
}