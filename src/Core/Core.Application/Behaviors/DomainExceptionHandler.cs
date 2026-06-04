using AstraFlow.Mediator;
using Core.Application.Common;
using Microsoft.Extensions.Logging;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow v1.6.0 <see cref="IRequestExceptionHandler{TRequest,TResponse,TException}"/>
/// that converts known SCRIPE domain exceptions into <see cref="Result{T}"/> failure
/// responses instead of letting them surface as 500 errors.
///
/// <para>
/// Handles:
/// <list type="bullet">
///   <item><see cref="InvalidOperationException"/> — general domain rule violations</item>
///   <item><see cref="UnauthorizedAccessException"/> — authorization failures (not from auth pipeline)</item>
///   <item><see cref="KeyNotFoundException"/> — entity not found</item>
/// </list>
/// </para>
///
/// <para>
/// Unexpected exceptions (e.g. <see cref="NullReferenceException"/>,
/// SqlException) are NOT handled here and propagate to the global
/// exception middleware which returns a sanitized 500.
/// </para>
/// </summary>
public sealed class DomainExceptionHandler<TRequest, TResponse, TException>
    : IRequestExceptionHandler<TRequest, TResponse, TException>
    where TRequest : IQuery<TResponse>
    where TResponse : class
    where TException : Exception
{
    private readonly ILogger<DomainExceptionHandler<TRequest, TResponse, TException>> _logger;

    public DomainExceptionHandler(
        ILogger<DomainExceptionHandler<TRequest, TResponse, TException>> logger)
    {
        _logger = logger;
    }

    public Task Handle(
        TRequest request,
        TException exception,
        RequestExceptionHandlerState<TResponse> state,
        CancellationToken cancellationToken)
    {
        // Only intercept expected domain-level exceptions
        if (!IsDomainException(exception))
            return Task.CompletedTask; // Propagate unexpected exceptions

        _logger.LogWarning(
            "[DomainException] {RequestType} — {ExceptionType}: {Message}",
            typeof(TRequest).Name,
            exception.GetType().Name,
            exception.Message);

        // Attempt to wrap in a Result<T> failure if TResponse supports it
        if (TryCreateFailureResult(exception.Message, out var failureResponse))
        {
            state.SetHandled(failureResponse!);
        }

        return Task.CompletedTask;
    }

    private static bool IsDomainException(Exception ex) =>
        ex is InvalidOperationException
           or UnauthorizedAccessException
           or KeyNotFoundException
           or ArgumentException;

    private static bool TryCreateFailureResult(string message, out TResponse? result)
    {
        // Check if TResponse is Result<TSomething> — use reflection to call .Fail()
        var responseType = typeof(TResponse);

        if (responseType.IsGenericType &&
            responseType.GetGenericTypeDefinition() == typeof(Result<>))
        {
            var failMethod = responseType.GetMethod(
                "Fail",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                [typeof(string)]);

            if (failMethod is not null)
            {
                result = (TResponse?)failMethod.Invoke(null, [message]);
                return result is not null;
            }
        }

        result = null;
        return false;
    }
}
