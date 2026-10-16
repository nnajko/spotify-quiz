using Application.Common.Models;

using Domain.Enums;

namespace Application.Common.Interfaces;

/// <summary>
/// Builds the quiz-generation prompt without calling the AI, so admins can see what a theme and
/// their guidance add. The song list is a short sample, since the real songs come from the
/// playlist at generation time.
/// </summary>
public interface IQuizPromptPreview
{
    string BuildQuizPrompt(QuizStyle style, QuizPromptExtras extras);

    /// <summary>The trivia prompt for a topic (15 questions, as for a medium quiz).</summary>
    string BuildTriviaPrompt(string topic, QuizStyle style, QuizPromptExtras extras);
}
