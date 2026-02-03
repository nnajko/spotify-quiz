namespace SharedKernel.Errors;

public static class QuizErrors
{
    public static readonly ApplicationError NotFound = new("Quiz.NotFound", "Quiz with the given id does not exist.");
    public static readonly ApplicationError GenerationFailed = new("Quiz.GenerationFailed", "Failed to generate the quiz.");
    public static readonly ApplicationError InsufficientSongs = new("Quiz.InsufficientSongs", "At least 2 songs are required to generate a quiz.");
}
