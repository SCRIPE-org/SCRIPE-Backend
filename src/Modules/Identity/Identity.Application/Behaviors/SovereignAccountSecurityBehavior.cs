using System.Reflection;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Identity.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior that enforces Sovereign Account Zero-Trust attributes
/// (<see cref="RequireSudoVerificationAttribute"/>, <see cref="RespectTravelShieldAttribute"/>,
/// and <see cref="AllowDelegatedExecutionAttribute"/>) before executing account mutation commands.
/// </summary>
/// <typeparam name="TRequest">The command request type.</typeparam>
/// <typeparam name="TResponse">The response type (<see cref="Result"/> or <see cref="Result{T}"/>).</typeparam>
public sealed class SovereignAccountSecurityBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly ICurrentUser _currentUser;

    public SovereignAccountSecurityBehavior(
        ISovereignAccountSecurityEvaluator securityEvaluator,
        ICurrentUser currentUser
    )
    {
        _securityEvaluator = securityEvaluator;
        _currentUser = currentUser;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        var requestType = typeof(TRequest);
        var requireSudo = requestType.GetCustomAttribute<RequireSudoVerificationAttribute>() is not null;
        var respectTravelShield = requestType.GetCustomAttribute<RespectTravelShieldAttribute>() is not null;
        var delegationAttr = requestType.GetCustomAttribute<AllowDelegatedExecutionAttribute>();

        if (!requireSudo && !respectTravelShield && delegationAttr is null)
        {
            return await next();
        }

        if (!typeof(Result).IsAssignableFrom(typeof(TResponse)))
        {
            return await next();
        }

        var adminId = ResolveAdminId(request) ?? _currentUser.Id;
        var tenantId = ResolveTenantId(request) ?? _currentUser.TenantId;

        if (adminId is null || adminId == Guid.Empty)
        {
            return await next();
        }

        var check = await _securityEvaluator.VerifyMutationPostureAsync(
            adminId.Value,
            tenantId,
            requireSudo,
            respectTravelShield,
            cancellationToken
        );

        if (check.IsFailure)
        {
            return CreateFailureResponse(check.Error);
        }

        return await next();
    }

    private static Guid? ResolveAdminId(TRequest request)
    {
        var prop = typeof(TRequest).GetProperty("AdminId", BindingFlags.Public | BindingFlags.Instance);
        if (prop?.GetValue(request) is Guid id && id != Guid.Empty)
        {
            return id;
        }
        return null;
    }

    private static Guid? ResolveTenantId(TRequest request)
    {
        var prop = typeof(TRequest).GetProperty("TenantId", BindingFlags.Public | BindingFlags.Instance);
        return prop?.GetValue(request) as Guid?;
    }

    private static TResponse CreateFailureResponse(Error error)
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
