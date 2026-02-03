namespace SharedKernel;

public sealed class Result<TValue> : Result
{
    internal Result(TValue? value, bool isSuccess, ApplicationError applicationError) : base(isSuccess, applicationError)
        => Value = value;

    public TValue Value => IsSuccess
        ? field!
        : throw new InvalidOperationException("The value of a failure result can not be accessed");

    public static implicit operator Result<TValue>(TValue? value) => Create(value);
}
