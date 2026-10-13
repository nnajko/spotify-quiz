namespace SharedKernel.Errors;

public static class ModerationErrors
{
    public static readonly ApplicationError TermNotFound = new("Moderation.TermNotFound", "The moderation term does not exist.");
    public static readonly ApplicationError TermAlreadyExists = new("Moderation.TermAlreadyExists", "This term is already on the list.");
    public static readonly ApplicationError TermInvalid = new("Moderation.TermInvalid", "The term has no letters or digits to match on.");
    public static readonly ApplicationError TooManyQuizIds = new("Moderation.TooManyQuizIds", "At most 100 quiz ids can be requested at once.");
    public static readonly ApplicationError ModerationOff = new("Moderation.Off", "Automated moderation is turned off.");
}
