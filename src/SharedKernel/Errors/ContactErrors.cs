namespace SharedKernel.Errors;

public static class ContactErrors
{
    public static readonly ApplicationError EmailSendFailed = new(
        "Contact.EmailSendFailed",
        "Failed to send the contact message. Please try again later.");

    public static readonly ApplicationError InvalidEmail = new(
        "Contact.InvalidEmail",
        "Please provide a valid email address.");

    public static readonly ApplicationError MessageTooLong = new(
        "Contact.MessageTooLong",
        "The message exceeds the maximum allowed length.");

    public static readonly ApplicationError MessageEmpty = new(
        "Contact.MessageEmpty",
        "Please provide a message.");

    public static readonly ApplicationError MessageNotFound = new(
        "Contact.MessageNotFound",
        "Contact message not found.");

    public static readonly ApplicationError InvalidStatus = new("Contact.InvalidStatus", "status must be 'all', 'unread' or 'read'.");

    public static readonly ApplicationError InvalidKind = new("Contact.InvalidKind", "kind must be 'all', 'contact' or 'feedback'.");
}