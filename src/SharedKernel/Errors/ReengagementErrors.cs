namespace SharedKernel.Errors;

public static class ReengagementErrors
{
    public static readonly ApplicationError RecipientNotFound = new("Reengagement.RecipientNotFound", "Re-engagement recipient not found.");
    public static readonly ApplicationError NothingToQueue = new("Reengagement.NothingToQueue", "No matching users to queue.");
    public static readonly ApplicationError AdminEmailNotFound = new("Reengagement.AdminEmailNotFound", "Could not find your account email.");
    public static readonly ApplicationError SinceInFuture = new("Reengagement.SinceInFuture", "The date cannot be in the future.");
}
