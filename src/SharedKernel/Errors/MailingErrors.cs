namespace SharedKernel.Errors;

public static class MailingErrors
{
    public static readonly ApplicationError NotFound = new("Mailing.NotFound", "Mailing not found.");

    public static readonly ApplicationError NotDraft = new(
        "Mailing.NotDraft", "Only drafts can be edited, deleted or started.");

    public static readonly ApplicationError InvalidState = new(
        "Mailing.InvalidState", "That isn't possible in the mailing's current state.");

    public static readonly ApplicationError InvalidAudience = new(
        "Mailing.InvalidAudience", "Unknown audience.");

    public static readonly ApplicationError NoRecipients = new(
        "Mailing.NoRecipients", "The mailing has no recipients.");

    public static readonly ApplicationError InvalidToken = new(
        "Mailing.InvalidToken", "The unsubscribe link is invalid.");

    public static readonly ApplicationError TestSendFailed = new(
        "Mailing.TestSendFailed", "The test email could not be sent.");
}
