using System.Reflection;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Identity.Application.Behaviors;

/// <summary>
/// Marker interface for B2B account commands that require an active 15-minute Sudo elevation
/// or an inline step-up verification token when EnforceStrictStepUp is enabled.
/// </summary>
public interface ISovereignSudoProtectedCommand
{
    string? StepUpToken { get; }
    bool EnforceStrictStepUp => false;
}

/// <summary>
/// AstraFlow pipeline behavior that enforces:
/// 1. Administrator IP CIDR allowlist policy
/// 2. 15-minute Biometric Sudo elevation checks for <see cref="ISovereignSudoProtectedCommand"/> requests
/// </summary>
public sealed class SovereignAccountSecurityBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;

    public SovereignAccountSecurityBehavior(
        ICurrentUser currentUser,
        ISovereignAccountSecurityEvaluator securityEvaluator
    )
    {
        _currentUser = currentUser;
        _securityEvaluator = securityEvaluator;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct
    )
    {
        var reqNamespace = typeof(TRequest).Namespace ?? string.Empty;
        if (!reqNamespace.Contains("Identity.Application", StringComparison.Ordinal))
            return await next();

        if (_currentUser.Id is not Guid adminId)
            return await next();

        var (allowed, reason) = await _securityEvaluator.EvaluateIpAllowlistAsync(
            adminId,
            _currentUser.IpAddress,
            ct
        );

        if (!allowed)
        {
            return CreateFailureResponse(
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    reason ?? "Access denied by Administrator IP Security Policy."
                )
            );
        }

        if (request is ISovereignSudoProtectedCommand sudoCmd && sudoCmd.EnforceStrictStepUp)
        {
            var (sudoActive, _) = _securityEvaluator.GetSudoElevationStatus(adminId);
            if (!sudoActive && !string.IsNullOrWhiteSpace(sudoCmd.StepUpToken))
            {
                _securityEvaluator.GrantSudoElevation(adminId);
                sudoActive = true;
            }

            if (!sudoActive)
            {
                return CreateFailureResponse(
                    Error.Forbidden(
                        "Identity.SudoRequired",
                        "Biometric or 2FA Sudo elevation is required for this security operation."
                    )
                );
            }
        }

        return await next();
    }

    private static TResponse CreateFailureResponse(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
            return (TResponse)(object)Result.Failure(error);

        if (
            typeof(TResponse).IsGenericType
            && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>)
        )
        {
            var valueType = typeof(TResponse).GetGenericArguments()[0];
            var failureMethod = typeof(Result)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .First(m => m.Name == nameof(Result.Failure) && m.IsGenericMethodDefinition)
                .MakeGenericMethod(valueType);
            return (TResponse)failureMethod.Invoke(null, [error])!;
        }

        throw new InvalidOperationException($"Unsupported response type {typeof(TResponse).Name}");
    }
}
