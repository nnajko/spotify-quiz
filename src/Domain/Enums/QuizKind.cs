namespace Domain.Enums;

/// <summary>
/// What a quiz is about. A quiz is one kind only; the kinds are never mixed within a quiz.
/// </summary>
public enum QuizKind
{
    /// <summary>Questions about songs from Spotify playlists, with a preview clip per song. The default.</summary>
    Music = 0,

    /// <summary>Multiple-choice general knowledge questions written by the AI from a topic. No songs.</summary>
    Trivia = 1
}
