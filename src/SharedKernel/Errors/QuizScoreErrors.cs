namespace SharedKernel.Errors;

public static class QuizScoreErrors
{
    public static readonly ApplicationError UnknownQuestion = new("QuizScore.UnknownQuestion", "The answers contain a question that is not part of this quiz.");
}
