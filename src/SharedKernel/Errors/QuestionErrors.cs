namespace SharedKernel.Errors;

public static class QuestionErrors
{
    public static readonly ApplicationError NotFound = new("Question.NotFound", "Question with the given id does not exist.");
    public static readonly ApplicationError NotAuthorized = new("Question.NotAuthorized", "You are not authorized to modify this question.");
}