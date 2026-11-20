using AstraFlow.FluentValidation;
using AstraFlow.Mediator;
using AstraFlow.OpenTelemetry;
using Core.Application.Common;
using Core.Application.Idempotency;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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
    private readonly AstraFlowValidationOptions _options;
    private readonly AstraFlowTelemetry? _telemetry;

    public ValidationBehavior(
        IEnumerable<IValidator<TRequest>> validators,
        IServiceProvider? serviceProvider = null,
        IOptions<AstraFlowValidationOptions>? options = null,
        AstraFlowTelemetry? telemetry = null
    )
    {
        _validators = validators;
        _serviceProvider = serviceProvider;
        _options = options?.Value ?? new AstraFlowValidationOptions();
        _telemetry = telemetry;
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

        // Run validators sequentially so validators sharing a scoped DbContext cannot
        // issue overlapping operations. AstraFlow's fail-fast option stops after the
        // first validator that reports failures; aggregate mode still collects all.
        var failures = new List<ValidationFailure>();
        foreach (var validator in _validators)
        {
            var validationResult = await validator.ValidateAsync(context, cancellationToken);
            var validatorFailures = validationResult
                .Errors.Where(failure => failure is not null)
                .ToList();
            if (validatorFailures.Count == 0)
            {
                continue;
            }

            failures.AddRange(validatorFailures);
            if (_options.FailFast)
            {
                break;
            }
        }

        if (failures.Count != 0)
        {
            _telemetry?.RecordValidationFindings(failures.Count);
            var astraErrors = failures
                .Select(failure => new AstraFlowValidationError(
                    failure.PropertyName,
                    _options.LocalizeMessage?.Invoke(failure) ?? failure.ErrorMessage,
                    failure.ErrorCode,
                    failure.Severity.ToString()
                ))
                .ToArray();
            var diagnosticsReport = AstraFlowValidationDiagnostics.CreateReport(astraErrors);
            var errorMessages =
                diagnosticsReport.ErrorCount > 0
                    ? string.Join("; ", astraErrors.Select(error => error.Message))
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
