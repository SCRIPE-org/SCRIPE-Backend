using Core.Application.Abstractions;
using Core.Application.Common;
using MediatR;

namespace Core.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior that checks edition-based feature availability before handler execution.
/// Commands opt-in by implementing <see cref="IRequireFeature"/>.
///
/// When the Entitlements module is not deployed, NoOpFeatureChecker returns true for all checks,
/// so this behavior is effectively a no-op — zero overhead, zero behavior change.
///
/// Pipeline order: Logging → Caching → Validation → FeatureCheck → Handler
/// </summary>
/// <typeparam name="TRequest">The request type</typeparam>
/// <typeparam name="TResponse">The response type (must be Result or Result&lt;T&gt;)</typeparam>
public sealed class FeatureCheckBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private readonly IFeatureChecker _featureChecker;
    private readonly ICurrentUser _currentUser;

    public FeatureCheckBehavior(IFeatureChecker featureChecker, ICurrentUser currentUser)
    {
        _featureChecker = featureChecker;
        _currentUser = currentUser;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        // Only check features for requests that opt-in via IRequireFeature
        if (request is not IRequireFeature featureRequest)
        {
            return await next();
        }

        // System admin / host-level operations bypass feature checks
        if (!_currentUser.TenantId.HasValue)
        {
            return await next();
        }

        var tenantId = _currentUser.TenantId.Value;
        var featureName = featureRequest.RequiredFeatureName;

        var isEnabled = await _featureChecker.IsEnabledAsync(
            tenantId,
            featureName,
            cancellationToken
        );

        if (!isEnabled)
        {
            var error = Error.Forbidden(
                $"Feature '{featureName}' is not available for your current plan. "
                    + "Please upgrade your Edition to access this feature."
            );

            // Create failure result — same pattern as ValidationBehavior
            if (typeof(TResponse) == typeof(Result))
            {
                return (TResponse)(object)Result.Failure(error);
            }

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
