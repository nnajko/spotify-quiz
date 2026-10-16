namespace Application.Common.Models;

/// <summary>A trivia quiz as returned by the AI, before validation.</summary>
public sealed class TriviaQuizInformation
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }
    public required IReadOnlyList<TriviaSectionInformation> Sections { get; init; }

    /// <summary>English keywords for the cover image search, comma-separated.</summary>
    public string? ImageSearchKeywords { get; init; }
}

public sealed class TriviaSectionInformation
{
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required IReadOnlyList<TriviaQuestionInformation> Questions { get; init; }
}

public sealed class TriviaQuestionInformation
{
    public required string Question { get; init; }
    public required string CorrectAnswer { get; init; }
    public required IReadOnlyList<string> WrongAnswers { get; init; }
}
