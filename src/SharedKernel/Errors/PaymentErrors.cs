namespace SharedKernel.Errors;

public static class PaymentErrors
{
    public static readonly ApplicationError InvalidPackage = new(
        "Payment.InvalidPackage",
        "The selected credit package is not valid.");

    public static readonly ApplicationError CheckoutFailed = new(
        "Payment.CheckoutFailed",
        "Failed to create checkout session. Please try again.");

    public static readonly ApplicationError WebhookVerificationFailed = new(
        "Payment.WebhookVerificationFailed",
        "Failed to verify webhook signature.");

    public static readonly ApplicationError WebhookProcessingFailed = new(
        "Payment.WebhookProcessingFailed",
        "Failed to process webhook event.");

    public static readonly ApplicationError InvalidMetadata = new(
        "Payment.InvalidMetadata",
        "The payment session is missing required metadata.");

    public static readonly ApplicationError UserNotFound = new(
        "Payment.UserNotFound",
        "The user associated with this payment was not found.");

    public static readonly ApplicationError WithdrawalWaiverRequired = new(
        "Payment.WithdrawalWaiverRequired",
        "You must agree to immediate delivery of the credits before purchasing.");
}