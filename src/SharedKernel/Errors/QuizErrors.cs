namespace SharedKernel.Errors;

public static class QuizErrors
{
    public static readonly ApplicationError NotFound = new("Quiz.NotFound", "Quiz with the given id does not exist.");
    public static readonly ApplicationError GenerationFailed = new("Quiz.GenerationFailed", "Failed to generate the quiz.");
    public static readonly ApplicationError InsufficientSongs = new("Quiz.InsufficientSongs", "At least 2 songs are required to generate a quiz.");
    public static readonly ApplicationError TooManySongs = new("Quiz.TooManySongs", "Maximum 25 songs are allowed per quiz.");
    public static readonly ApplicationError NotAuthorized = new("Quiz.NotAuthorized", "You are not authorized to modify this quiz.");

    // Publication status errors
    public static readonly ApplicationError AlreadyPending = new("Quiz.AlreadyPending", "This quiz is already pending approval.");
    public static readonly ApplicationError AlreadyApproved = new("Quiz.AlreadyApproved", "This quiz is already approved.");
    public static readonly ApplicationError AlreadyRejected = new("Quiz.AlreadyRejected", "This quiz has been rejected and cannot be resubmitted.");
    public static readonly ApplicationError NotPending = new("Quiz.NotPending", "This quiz is not pending approval.");
    public static readonly ApplicationError CannotWithdraw = new("Quiz.CannotWithdraw", "Only pending quizzes can be withdrawn.");
    public static readonly ApplicationError CannotSubmit = new("Quiz.CannotSubmit", "This quiz cannot be submitted for approval.");

    public static readonly ApplicationError InvalidSectionOrder = new("Quiz.InvalidSectionOrder", "The provided section order list does not match this quiz's sections.");
    public static readonly ApplicationError RegenerationLimitReached = new("Quiz.RegenerationLimitReached", "You've reached the question-regeneration limit for this quiz.");
}