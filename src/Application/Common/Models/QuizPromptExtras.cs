namespace Application.Common.Models;

/// <summary>
/// Optional additions to the quiz-generation prompt: a seasonal theme and free-text guidance
/// written by an admin in the backoffice.
/// </summary>
/// <param name="Theme">Season slug from <see cref="Domain.Common.SeasonCatalog"/>.</param>
/// <param name="Guidance">Admin-only extra instructions, already trimmed and length-checked.</param>
public sealed record QuizPromptExtras(string? Theme, string? Guidance)
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(Theme) && string.IsNullOrWhiteSpace(Guidance);
}
