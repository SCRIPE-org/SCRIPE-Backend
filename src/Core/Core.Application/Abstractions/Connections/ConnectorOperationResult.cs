namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Typed outcome classification for connector operations and pre-call gates.
/// Prevents raw <see cref="NotSupportedException"/> leaks across module boundaries.
/// </summary>
public enum ConnectorOperationOutcome
{
    Succeeded = 0,
    UnsupportedCapability = 1,
    UnauthorizedBinding = 2,
    StaleCredential = 3,
    AccountMismatch = 4,
    TransientFailure = 5,
    UnknownOutcome = 6,
}

/// <summary>
/// Non-generic connector operation result paired with typed <see cref="Core.Application.Common.Error"/>.
/// </summary>
public sealed record ConnectorOperationResult(
    ConnectorOperationOutcome Outcome,
    Error Error
)
{
    public bool IsSuccess => Outcome == ConnectorOperationOutcome.Succeeded;

    public static ConnectorOperationResult Success() =>
        new(ConnectorOperationOutcome.Succeeded, Error.None);

    public static ConnectorOperationResult Failure(
        ConnectorOperationOutcome outcome,
        Error error
    ) => new(outcome, error);

    public static ConnectorOperationResult<T> Success<T>(T value) =>
        new(ConnectorOperationOutcome.Succeeded, value, Error.None);

    public static ConnectorOperationResult<T> Failure<T>(
        ConnectorOperationOutcome outcome,
        Error error
    ) => new(outcome, default, error);

    public Result ToResult() => IsSuccess ? Result.Success() : Result.Failure(Error);
}

/// <summary>
/// Generic connector operation result carrying a typed payload on <see cref="ConnectorOperationOutcome.Succeeded"/>.
/// </summary>
public sealed record ConnectorOperationResult<T>(
    ConnectorOperationOutcome Outcome,
    T? Value,
    Error Error
)
{
    public bool IsSuccess => Outcome == ConnectorOperationOutcome.Succeeded && Value is not null;

    public Result<T> ToResult() =>
        IsSuccess ? Result.Success(Value!) : Result.Failure<T>(Error);
}
