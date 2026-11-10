using AstraFlow.FluentValidation;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior that validates requests using FluentValidation.
/// Runs before the handler and returns validation errors as Result.Failure.
/// </summary>
/// <typeparam name="TRequest">The request type</typeparam>
/// <typeparam name="TResponse">The response type</typeparam>
/// <summary>
/// Represents the ValidationBehavior type.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;
    private readonly IServiceProvider? _serviceProvider;

    public ValidationBehavior(
        IEnumerable<IValidator<TRequest>> validators,
        IServiceProvider? serviceProvider = null
    )
    {
        _validators = validators;
        _serviceProvider = serviceProvider;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        // Hydrate IdempotencyKey from ambient IIdempotencyContext before running validators
        IdempotencyKeyHydrator<TRequest>.SynchronizeAndResolveKey(
            request,
            _serviceProvider?.GetService<IIdempotencyContext>()
        );

        if (!_validators.Any())
        {
            return await next();
        }

        if (!typeof(Result).IsAssignableFrom(typeof(TResponse)))
        {
            return await next();
        }

        var context = new ValidationContext<TRequest>(request);

        var validationResults = await Task.WhenAll(
            _validators.Select(v => v.ValidateAsync(context, cancellationToken))
        );

        var failures = validationResults.SelectMany(r => r.Errors).Where(f => f != null).ToList();

        if (failures.Count != 0)
        {
            var astraErrors = failures.Select(f => new AstraFlowValidationError(
                f.PropertyName,
                f.ErrorMessage,
                f.ErrorCode,
                f.Severity.ToString()
            ));
            var diagnosticsReport = AstraFlowValidationDiagnostics.CreateReport(astraErrors);
            var errorMessages =
                diagnosticsReport.ErrorCount > 0
                    ? string.Join("; ", failures.Select(f => f.ErrorMessage))
                    : "Validation failed.";
            var error = Error.Validation(errorMessages);

            // Create failure result - we need to handle both Result and Result<T>
            if (typeof(TResponse) == typeof(Result))
            {
                return (TResponse)(object)Result.Failure(error);
            }

            // For Result<T>, we need to create a failure using reflection or a factory
            var resultType = typeof(TResponse);
            if (
                resultType.IsGenericType
                && resultType.GetGenericTypeDefinition() == typeof(Result<>)
            )
            {
                var valueType = resultType.GetGenericArguments()[0];
                var failureMethod = typeof(Result)
                    .GetMethod(nameof(Result.Failure), 1, [typeof(Error)])!
                    .MakeGenericMethod(valueType);
                return (TResponse)failureMethod.Invoke(null, [error])!;
            }

            return (TResponse)(object)Result.Failure(error);
        }

        return await next();
    }
}
