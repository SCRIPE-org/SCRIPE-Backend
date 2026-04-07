using Core.Application.Abstractions;
using Core.Application.Common;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Behaviors;

/// <summary>
/// MediatR pipeline behavior that enforces user-level feature gating.
/// Commands implement <see cref="IRequireUserFeature"/> to opt-in.
/// Resolution chain: UserPlanOverride → TenantPlanFeature → ModuleDefault.
/// </summary>
public class UserFeatureCheckBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    private readonly IUserFeatureChecker _featureChecker;
    private readonly ILogger<UserFeatureCheckBehavior<TRequest, TResponse>> _logger;

    public UserFeatureCheckBehavior(
        IUserFeatureChecker featureChecker,
        ILogger<UserFeatureCheckBehavior<TRequest, TResponse>> logger)
    {
        _featureChecker = featureChecker;
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // Only check for requests that opt-in via IRequireUserFeature
        if (request is not IRequireUserFeature featureRequest)
            return await next();

        // Extract tenant/user context from the request
        var (tenantId, userId) = ExtractContext(request);

        if (tenantId == Guid.Empty || userId == Guid.Empty)
        {
            // Cannot check features without context — allow through
            _logger.LogWarning(
                "UserFeatureCheckBehavior skipped — no tenant/user context for feature {Feature}",
                featureRequest.FeatureKey);
            return await next();
        }

        if (featureRequest.CheckType == UserFeatureCheckType.BooleanCheck)
        {
            var isEnabled = await _featureChecker.IsEnabledAsync(
                userId, tenantId, featureRequest.FeatureKey, cancellationToken);

            if (!isEnabled)
            {
                _logger.LogWarning(
                    "User feature check failed: Tenant={TenantId}, User={UserId}, Feature={Feature}",
                    tenantId, userId, featureRequest.FeatureKey);

                return CreateFailureResult(
                    $"Feature '{featureRequest.FeatureKey}' is not available on your current plan.");
            }
        }
        else if (featureRequest.CheckType == UserFeatureCheckType.QuotaIncrement)
        {
            var limit = await _featureChecker.GetLimitAsync(
                userId, tenantId, featureRequest.FeatureKey, cancellationToken);

            if (limit != -1) // -1 = unlimited
            {
                _logger.LogWarning(
                    "Quota check: Tenant={TenantId}, User={UserId}, Feature={Feature}, Limit={Limit}",
                    tenantId, userId, featureRequest.FeatureKey, limit);

                // NOTE: Actual usage counting is handled by the individual command handler
                // This behavior only checks if there IS a limit configured
            }
        }

        return await next();
    }

    /// <summary>
    /// Extract tenant/user IDs from request if available.
    /// Looks for TenantId/UserId properties via reflection.
    /// </summary>
    private static (Guid TenantId, Guid UserId) ExtractContext(TRequest request)
    {
        var type = request.GetType();
        var tenantId = Guid.Empty;
        var userId = Guid.Empty;

        var tenantProp = type.GetProperty("TenantId");
        if (tenantProp != null)
        {
            var val = tenantProp.GetValue(request);
            if (val is string s && Guid.TryParse(s, out var tid))
                tenantId = tid;
            else if (val is Guid g)
                tenantId = g;
        }

        var userProp = type.GetProperty("UserId");
        if (userProp != null)
        {
            var val = userProp.GetValue(request);
            if (val is string s && Guid.TryParse(s, out var uid))
                userId = uid;
            else if (val is Guid g)
                userId = g;
        }

        return (tenantId, userId);
    }

    private static TResponse CreateFailureResult(string message)
    {
        var error = Error.Forbidden(message);

        // For non-generic Result
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Failure(error);

        // For Result<T>, use static Failure<T> via reflection on the inner type
        var responseType = typeof(TResponse);
        if (
            responseType.IsGenericType
            && responseType.GetGenericTypeDefinition() == typeof(Result<>)
        )
        {
            var innerType = responseType.GetGenericArguments()[0];
            var failureMethod = typeof(Result)
                .GetMethod(nameof(Result.Failure), 1, new[] { typeof(Error) })!
                .MakeGenericMethod(innerType);
            return (TResponse)failureMethod.Invoke(null, new object[] { error })!;
        }

        throw new UnauthorizedAccessException(message);
    }
}
