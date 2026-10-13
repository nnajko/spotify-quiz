namespace SharedKernel.Errors;

public static class SectionErrors
{
    public static readonly ApplicationError NotFound = new("Section.NotFound", "Section with the given id does not exist.");
    public static readonly ApplicationError NotAuthorized = new("Section.NotAuthorized", "You are not authorized to modify this section.");

    public static readonly ApplicationError TooManyQuestions = new("Section.TooManyQuestions", "This section has reached the maximum number of questions.");
    public static readonly ApplicationError InvalidQuestionOrder = new("Section.InvalidQuestionOrder", "The provided question order list does not match this section's questions.");
}