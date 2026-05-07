namespace SharedKernel.Errors;

public static class QuizRatingErrors
{
    public static readonly ApplicationError InvalidStars = new(
        "QuizRating.InvalidStars",
        "Star rating must be between 1 and 5.");

    public static readonly ApplicationError CannotRateOwn = new(
        "QuizRating.CannotRateOwn",
        "You cannot rate your own quiz.");

    public static readonly ApplicationError QuizNotPublic = new(
        "QuizRating.QuizNotPublic",
        "Only approved (public) quizzes can be rated.");

    public static readonly ApplicationError NotFound = new(
        "QuizRating.NotFound",
        "Rating not found.");
}
