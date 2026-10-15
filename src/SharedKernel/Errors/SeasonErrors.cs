namespace SharedKernel.Errors;

public static class SeasonErrors
{
    public static readonly ApplicationError NotFound = new("Season.NotFound", "Season not found.");

    public static readonly ApplicationError TooManyQuizzes = new(
        "Season.TooManyQuizzes", $"A season can have at most {MaxQuizzes} quizzes.");

    public static readonly ApplicationError DuplicateQuiz = new(
        "Season.DuplicateQuiz", "The same quiz is listed more than once.");

    public static readonly ApplicationError QuizNotFound = new(
        "Season.QuizNotFound", "One or more quizzes were not found.");

    public static readonly ApplicationError QuizNotPublished = new(
        "Season.QuizNotPublished", "Only published quizzes can be added to a season.");

    /// <summary>Max curated quizzes per season page.</summary>
    public const int MaxQuizzes = 50;
}
