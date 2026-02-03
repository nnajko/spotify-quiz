namespace SharedKernel;

public class Result
{
    protected Result(bool isSuccess, ApplicationError applicationError)
    {
        if (isSuccess && applicationError != ApplicationError.None)
        {
            throw new InvalidOperationException();
        }

        if (!isSuccess && applicationError == ApplicationError.None)
        {
            throw new InvalidOperationException();
        }

        IsSuccess = isSuccess;
        ApplicationError = applicationError;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public ApplicationError ApplicationError { get; }

    public static Result Success() => new(true, ApplicationError.None);

    public static Result<TValue> Success<TValue>(TValue value) => new(value, true, ApplicationError.None);

    public static Result Failure(ApplicationError applicationError) => new(false, applicationError);

    public static Result<TValue> Failure<TValue>(ApplicationError applicationError) => new(default, false, applicationError);

    public static Result Create(bool condition) => condition ? Success() : Failure(ApplicationError.ConditionNotMet);

    public static Result<TValue> Create<TValue>(TValue? value) =>
        value is not null ? Success(value) : Failure<TValue>(ApplicationError.NullValue);
}