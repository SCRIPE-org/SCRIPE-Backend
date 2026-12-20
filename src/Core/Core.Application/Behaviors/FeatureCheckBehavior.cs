using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior that checks edition-based feature availability before handler execution.
/// Commands opt-in by implementing <see cref="IRequireFeature"/>.
///
/// When the Entitlements module is not deployed, NoOpFeatureChecker returns true for all checks,
/// so this behavior is effectively a no-op — zero overhead, zero behavior change.
///
/// Default pipeline order is configured through <see cref="ScripeMediatorOptions.DefaultPipelineOrder"/>.
/// </summary>
/// <typeparam name="TRequest">The request type</typeparam>
/// <typeparam name="TResponse">The response type (must be Result or Result&lt;T&gt;)</typeparam>
/// <summary>
/// Represents the FeatureCheckBehavior type.
/// </summary>
public sealed class FeatureCheckBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IFeatureChecker _featureChecker;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _localizer;

    public FeatureCheckBehavior(
        IFeatureChecker featureChecker,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _featureChecker = featureChecker;
        _currentUser = currentUser;
        _localizer = localizer;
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

        if (!typeof(Result).IsAssignableFrom(typeof(TResponse)))
        {
            return await next();
        }

        // Platform-host system-protected admin bypasses tenant feature gates only outside tenant scope
        if (!_currentUser.TenantId.HasValue && _currentUser.IsSystemProtectedAdmin)
        {
            return await next();
        }

        // Platform super admins (TenantId == null AND IsSuperAdmin) bypass feature checks.
        // Feature gating is tenant-scoped; platform-level super admins operate above
        // any single tenant and cannot be gated by edition features.
        if (!_currentUser.TenantId.HasValue && _currentUser.IsSuperAdmin)
        {
            return await next();
        }

        // Authenticated Platform Admins (no home tenant and not operating under standing membership)
        // may run platform-level identity-provider commands even while X-Tenant-Context points to a
        // target tenant (PBAC is still enforced at the controller). For Integrations.Enabled and
        // Marketplace.Enabled, only tenant-less platform catalog/singleton operations (TenantId == null)
        // bypass edition gating; tenant-scoped writes/reads under X-Tenant-Context still enforce
        // edition flags.
        var isPlatformAdminContext =
            !_currentUser.ClaimTenantId.HasValue
            && !_currentUser.IsMembershipContext
            && _currentUser.IsAuthenticated
            && _currentUser.IsAdmin;
        if (
            isPlatformAdminContext
            && (
                IsPlatformLevelFeature(featureRequest.RequiredFeatureName)
                || (
                    !_currentUser.TenantId.HasValue
                    && (
                        featureRequest.RequiredFeatureName.StartsWith(
                            "Integrations.Enabled",
                            StringComparison.OrdinalIgnoreCase
                        )
                        || featureRequest.RequiredFeatureName.StartsWith(
                            "Marketplace.Enabled",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                )
            )
        )
        {
            return await next();
        }

        if (!_currentUser.TenantId.HasValue)
        {
            return CreateFailureResult(
                Error.Forbidden("Tenant context is required for feature-gated requests.")
            );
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
            var error = Error.Forbidden(_localizer["feature.notAvailable"]);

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

    /// <summary>
    /// Feature gates that describe platform-level (tenant-independent) capabilities which a Platform Admin
    /// may exercise without a tenant context.
    /// </summary>
    private static readonly string[] PlatformLevelFeaturePrefixes = ["Identity.IdentityProviders"];

    private static bool IsPlatformLevelFeature(string? featureName) =>
        !string.IsNullOrEmpty(featureName)
        && PlatformLevelFeaturePrefixes.Any(prefix =>
            featureName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        );

    private static TResponse CreateFailureResult(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)(object)Result.Failure(error);
        }

        var resultType = typeof(TResponse);
        if (resultType.IsGenericType && resultType.GetGenericTypeDefinition() == typeof(Result<>))
        {
            var valueType = resultType.GetGenericArguments()[0];
            var failureMethod = typeof(Result)
                .GetMethod(nameof(Result.Failure), 1, [typeof(Error)])!
                .MakeGenericMethod(valueType);
            return (TResponse)failureMethod.Invoke(null, [error])!;
        }

        return (TResponse)(object)Result.Failure(error);
    }
}
