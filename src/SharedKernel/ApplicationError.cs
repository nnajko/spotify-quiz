namespace SharedKernel;

public sealed record ApplicationError(string Code, string Message)
{
    public static readonly ApplicationError None = new(string.Empty, string.Empty);
    public static readonly ApplicationError NullValue = new("Error.NullValue", "The specified result value is null.");
    public static readonly ApplicationError ConditionNotMet = new("Error.ConditionNotMet", "The specified condition is not met.");
}
