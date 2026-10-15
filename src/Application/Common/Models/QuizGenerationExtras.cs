namespace Application.Common.Models;

/// <summary>
/// Optional settings carried from a generate request to the background job: the prompt
/// additions plus what to do with the quiz once it's saved (admin generations only).
/// </summary>
public sealed record QuizGenerationExtras
{
    /// <summary>Season slug that themes the prompt.</summary>
    public string? Theme { get; init; }

    /// <summary>Admin guidance added to the prompt.</summary>
    public string? PromptGuidance { get; init; }

    /// <summary>Season slug whose curated list the finished quiz is appended to.</summary>
    public string? AddToSeason { get; init; }

    /// <summary>Publish (approve) the quiz as soon as it's generated.</summary>
    public bool PublishImmediately { get; init; }

    /// <summary>The admin recorded as reviewer when the quiz is published immediately.</summary>
    public Guid? ReviewerId { get; init; }

    public QuizPromptExtras PromptExtras => new(Theme, PromptGuidance);
}
