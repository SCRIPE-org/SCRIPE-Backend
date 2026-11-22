using System.Linq;
using System.Reflection;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow <see cref="IRequestExceptionHandler{TRequest,TResponse,TException}"/> that converts
/// known SCRIPE domain exceptions into <see cref="Result"/>/<see cref="Result{T}"/> failure
/// responses instead of letting them surface as uncontrolled 500 errors.
///
/// <para>
/// Handles:
/// <list type="bullet">
///   <item><see cref="KeyNotFoundException"/> — entity not found (maps to <see cref="ErrorType.NotFound"/>)</item>
///   <item><see cref="UnauthorizedAccessException"/> — authorization failures raised by domain/handler
///   code rather than the ASP.NET Core authentication/authorization middleware (maps to
///   <see cref="ErrorType.Forbidden"/> — the caller IS authenticated, just not allowed to do this).</item>
///   <item><see cref="ArgumentException"/> (and subclasses) — bad input that reached the domain layer
///   (maps to <see cref="ErrorType.Validation"/>)</item>
///   <item><see cref="InvalidOperationException"/> — general "not valid given current state" domain
///   rule violations (maps to <see cref="ErrorType.Conflict"/>)</item>
/// </list>
/// </para>
///
/// <para>
/// Applies uniformly to <see cref="Core.Application.Abstractions.ICommand"/>,
/// <see cref="Core.Application.Abstractions.ICommand{TResult}"/>, and
/// <see cref="Core.Application.Abstractions.IQuery{TResponse}"/> — i.e. anything whose response is
/// <see cref="Result"/> or <see cref="Result{TValue}"/>, constrained only on the shared
/// <see cref="IRequest{TResponse}"/> base so commands are covered too, not just queries. Requests
/// whose response is not a <see cref="Result"/> type are left completely untouched and the
/// exception continues to propagate.
/// </para>
///
/// <para>
/// Unexpected exceptions (e.g. <see cref="NullReferenceException"/>, SqlException) are NOT handled
/// here and propagate to the global exception middleware which returns a sanitized 500.
/// </para>
/// </summary>
public sealed class DomainExceptionHandler<TRequest, TResponse, TException>
    : IRequestExceptionHandler<TRequest, TResponse, TException>
    where TRequest : IRequest<TResponse>
    where TResponse : class
    where TException : Exception
{
    private readonly ILogger<DomainExceptionHandler<TRequest, TResponse, TException>> _logger;

    public DomainExceptionHandler(
        ILogger<DomainExceptionHandler<TRequest, TResponse, TException>> logger
    )
    {
        _logger = logger;
    }

    public Task Handle(
        TRequest request,
        TException exception,
        RequestExceptionHandlerState<TResponse> state,
        CancellationToken cancellationToken
    )
    {
        // Only intercept expected domain-level exceptions.
        if (!IsDomainException(exception))
            return Task.CompletedTask; // Propagate unexpected exceptions

        // Only intercept when TResponse is actually a Result/Result<T>. Anything else
        // (e.g. a query returning a raw DTO) is left alone and continues to propagate.
        if (!TryCreateFailureResult(MapToError(exception), out var failureResponse))
            return Task.CompletedTask;

        _logger.LogWarning(
            "[DomainException] {RequestType} — {ExceptionType}: {Message}",
            typeof(TRequest).Name,
            exception.GetType().Name,
            exception.Message
        );

        state.SetHandled(failureResponse!);

        return Task.CompletedTask;
    }

    private static bool IsDomainException(Exception ex) =>
        ex
            is InvalidOperationException
                or UnauthorizedAccessException
                or KeyNotFoundException
                or ArgumentException
        || ex.GetType().Name == "DbUpdateConcurrencyException";

    /// <summary>
    /// Maps a handled domain exception to a typed <see cref="Error"/>. Order matters:
    /// <see cref="KeyNotFoundException"/> and <see cref="ArgumentException"/> are not related to
    /// <see cref="InvalidOperationException"/>, so a plain type switch is unambiguous here.
    /// </summary>
    private static Error MapToError(Exception exception) =>
        exception switch
        {
            KeyNotFoundException => Error.NotFound(ErrorCodes.NotFound, exception.Message),
            UnauthorizedAccessException => Error.Forbidden(ErrorCodes.Forbidden, exception.Message),
            ArgumentException => Error.Validation(ErrorCodes.ValidationFailed, exception.Message),
            _ when exception.GetType().Name == "DbUpdateConcurrencyException" => Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                "The entity was modified or deleted by another operation."
            ),
            InvalidOperationException => Error.Conflict(
                ErrorCodes.OperationConflict,
                exception.Message
            ),
            _ => Error.Problem(ErrorCodes.InternalError, exception.Message),
        };

    /// <summary>
    /// Builds a failure <typeparamref name="TResponse"/> from <paramref name="error"/> when
    /// <typeparamref name="TResponse"/> is <see cref="Result"/> or <see cref="Result{TValue}"/>.
    /// Returns false (leaving the exception to propagate) for any other response shape.
    /// </summary>
    private static bool TryCreateFailureResult(Error error, out TResponse? result)
    {
        var responseType = typeof(TResponse);

        // Plain Result (void ICommand) — the real, non-generic API. No reflection needed:
        // when responseType is exactly typeof(Result), TResponse IS Result.
        if (responseType == typeof(Result))
        {
            result = (TResponse)(object)Result.Failure(error);
            return true;
        }

        // Result<TValue> (ICommand<TResult> / IQuery<Result<T>>) — TValue is only known at
        // runtime, so invoke the real static generic factory Result.Failure<TValue>(Error)
        // (NOT the non-existent Result<T>.Fail(string)) via reflection.
        if (
            responseType.IsGenericType
            && responseType.GetGenericTypeDefinition() == typeof(Result<>)
        )
        {
            var valueType = responseType.GetGenericArguments()[0];

            var failureMethod = typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(m =>
                    m.Name == nameof(Result.Failure)
                    && m.IsGenericMethodDefinition
                    && m.GetGenericArguments().Length == 1
                )
                .MakeGenericMethod(valueType);

            result = (TResponse?)failureMethod.Invoke(null, [error]);
            return result is not null;
        }

        result = null;
        return false;
    }
}
