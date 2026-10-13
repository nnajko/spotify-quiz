namespace SharedKernel.Errors;

public static class QuizReportErrors
{
    public static readonly ApplicationError UnknownQuestion = new("QuizReport.UnknownQuestion", "The reported question is not part of this quiz.");
    public static readonly ApplicationError InvalidReason = new("QuizReport.InvalidReason", "Unknown report reason.");
    public static readonly ApplicationError CommentTooLong = new("QuizReport.CommentTooLong", "The comment is too long.");
    public static readonly ApplicationError RateLimited = new("QuizReport.RateLimited", "Too many reports. Please try again later.");
    public static readonly ApplicationError NotFound = new("QuizReport.NotFound", "The report was not found.");
    public static readonly ApplicationError NotAuthorized = new("QuizReport.NotAuthorized", "You are not allowed to handle this report.");
    public static readonly ApplicationError AlreadyClosed = new("QuizReport.AlreadyClosed", "The report has already been handled.");
}
