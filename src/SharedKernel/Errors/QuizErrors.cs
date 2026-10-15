namespace SharedKernel.Errors;

public static class QuizErrors
{
    public static readonly ApplicationError NotFound = new("Quiz.NotFound", "Quiz with the given id does not exist.");
    public static readonly ApplicationError GenerationFailed = new("Quiz.GenerationFailed", "Failed to generate the quiz.");
    public static readonly ApplicationError InsufficientSongs = new("Quiz.InsufficientSongs", "At least 2 songs are required to generate a quiz.");
    public static readonly ApplicationError TooManySongs = new("Quiz.TooManySongs", "Maximum 25 songs are allowed per quiz.");
    public static readonly ApplicationError TooManySongsForFreeTier = new("Quiz.TooManySongsForFreeTier", "Free quizzes are limited to 10 songs. Buy credits to create quizzes with up to 25 songs.");
    public static readonly ApplicationError NotAuthorized = new("Quiz.NotAuthorized", "You are not authorized to modify this quiz.");

    // Publication status errors
    public static readonly ApplicationError AlreadyPending = new("Quiz.AlreadyPending", "This quiz is already pending approval.");
    public static readonly ApplicationError AlreadyApproved = new("Quiz.AlreadyApproved", "This quiz is already approved.");
    public static readonly ApplicationError AlreadyRejected = new("Quiz.AlreadyRejected", "This quiz has been rejected and cannot be resubmitted.");
    public static readonly ApplicationError NotPending = new("Quiz.NotPending", "This quiz is not pending approval.");
    public static readonly ApplicationError CannotWithdraw = new("Quiz.CannotWithdraw", "Only pending quizzes can be withdrawn.");
    public static readonly ApplicationError CannotSubmit = new("Quiz.CannotSubmit", "This quiz cannot be submitted for approval.");

    public static readonly ApplicationError TooManySections = new("Quiz.TooManySections", "This quiz has reached the maximum number of sections.");
    public static readonly ApplicationError InvalidSectionOrder = new("Quiz.InvalidSectionOrder", "The provided section order list does not match this quiz's sections.");
    public static readonly ApplicationError RemixRateLimited = new("Quiz.RemixRateLimited", "You've remixed many quizzes recently. Please try again later.");
    public static readonly ApplicationError NoSourcePlaylists = new("Quiz.NoSourcePlaylists", "This quiz was created before playlist information was saved, so its songs can't be swapped. Delete the question instead.");
    public static readonly ApplicationError NoReplacementSongs = new("Quiz.NoReplacementSongs", "All songs from the quiz's playlists are already in the quiz.");
    public static readonly ApplicationError RegenerationLimitReached = new("Quiz.RegenerationLimitReached", "You've reached the question-regeneration limit for this quiz.");
    public static readonly ApplicationError InvalidSort = new("Quiz.InvalidSort", "Unknown sort column.");
    public static readonly ApplicationError InvalidStyle = new("Quiz.InvalidStyle", "Style must be Festive, Classic or Nerdy.");
    public static readonly ApplicationError GuidanceTooLong = new("Quiz.GuidanceTooLong", "Prompt guidance must not exceed 1000 characters.");
}