namespace SharedKernel.Errors;

public static class CreditErrors
{
    public static readonly ApplicationError InsufficientCredits = new(
        "Credit.InsufficientCredits",
        "You don't have enough credits to generate a quiz.");

    public static readonly ApplicationError RateLimitExceeded = new(
        "Credit.RateLimitExceeded",
        "Please wait 30 minutes between quiz generations.");

    public static readonly ApplicationError NotFound = new(
        "Credit.NotFound",
        "Credit not found.");

    public static readonly ApplicationError AlreadyUsed = new(
        "Credit.AlreadyUsed",
        "This credit has already been used.");

    public static readonly ApplicationError Expired = new(
        "Credit.Expired",
        "This credit has expired.");

    public static readonly ApplicationError RefundFailed = new(
        "Credit.RefundFailed",
        "Failed to refund the credit.");
}
