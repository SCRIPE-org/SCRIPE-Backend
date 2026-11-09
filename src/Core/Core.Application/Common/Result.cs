namespace Core.Application.Common;

/// <summary>
/// Represents the result of an operation. Implements the Result Pattern for error handling.
/// Use instead of throwing exceptions for expected failures.
/// </summary>
public class Result
{
    protected Result(bool isSuccess, Error error, bool isIdempotentReplay = false)
    {
        if ((isSuccess && error != Error.None) || (!isSuccess && error == Error.None))
        {
            throw new ArgumentException("Invalid error state", nameof(error));
        }

        IsSuccess = isSuccess;
        Error = error;
        _isIdempotentReplay = isSuccess && isIdempotentReplay;
    }

    private readonly bool _isIdempotentReplay;

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    public bool IsReplay() => _isIdempotentReplay;

    public static Result Success() => new(true, Error.None);

    public static Result Replay() => new(true, Error.None, isIdempotentReplay: true);

    public static Result Failure(Error error) => new(false, error);

    public static Result<TValue> Success<TValue>(TValue value) => new(value, true, Error.None);

    public static Result<TValue> Replay<TValue>(TValue value) =>
        new(value, true, Error.None, isIdempotentReplay: true);

    public static Result<TValue> Failure<TValue>(Error error) => new(default, false, error);

    public Result WithIdempotentReplay(bool isReplay = true) =>
        IsSuccess ? new(true, Error.None, isIdempotentReplay: isReplay) : this;

    // Implicit conversion from Error to Result
    public static implicit operator Result(Error error) => Failure(error);
}

/// <summary>
/// Represents the result of an operation that returns a value
/// </summary>
/// <typeparam name="TValue">The type of the value</typeparam>
/// <summary>
/// Represents the Result type.
/// </summary>
public class Result<TValue> : Result
{
    private readonly TValue? _value;

    protected internal Result(
        TValue? value,
        bool isSuccess,
        Error error,
        bool isIdempotentReplay = false
    )
        : base(isSuccess, error, isIdempotentReplay)
    {
        _value = value;
    }

    public new Result<TValue> WithIdempotentReplay(bool isReplay = true) =>
        IsSuccess ? new(_value, true, Error.None, isIdempotentReplay: isReplay) : this;

    /// <summary>
    /// Gets the value. Throws if the result is a failure.
    /// </summary>
    public TValue Value =>
        IsSuccess
            ? _value!
            : throw new InvalidOperationException("Cannot access value of a failed result");

    /// <summary>
    /// Gets the value or default if failed
    /// </summary>
    public TValue? ValueOrDefault => _value;

    // Implicit conversion from value to Result<TValue>
    public static implicit operator Result<TValue>(TValue value) => Success(value);

    // Implicit conversion from Error to Result<TValue>
    public static implicit operator Result<TValue>(Error error) => Failure<TValue>(error);
}
