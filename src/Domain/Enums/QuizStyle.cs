namespace Domain.Enums;

/// <summary>
/// The tone and difficulty the AI aims for when writing a quiz's questions.
/// </summary>
public enum QuizStyle
{
    /// <summary>
    /// Mostly easy-to-medium, playful questions for a mixed party crowd.
    /// </summary>
    Festive = 0,

    /// <summary>
    /// A balanced mix of easy, medium and hard questions. The default.
    /// </summary>
    Classic = 1,

    /// <summary>
    /// Medium-to-hard questions and deep cuts for music enthusiasts.
    /// </summary>
    Nerdy = 2
}
