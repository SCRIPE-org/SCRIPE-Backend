using System.Reflection;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;

namespace Identity.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior that enforces:
/// 1. Administrator IP CIDR allowlist policy
/// 2. 15-minute cryptographic session-bound Sudo elevation checks for <see cref="ISovereignSudoProtectedCommand"/>
/// requests (strictly prioritizing explicit <c>X-Sudo-Token</c> headers before session-bound
/// <c>scripe_sudo_token</c> HttpOnly cookie fallback).
/// </summary>
public sealed class SovereignAccountSecurityBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ICurrentUser _currentUser;
    private readonly ISovereignAccountSecurityEvaluator _securityEvaluator;
    private readonly ISudoService _sudoService;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="SovereignAccountSecurityBehavior{TRequest, TResponse}"/>.
    /// </summary>
    public SovereignAccountSecurityBehavior(
        ICurrentUser currentUser,
        ISovereignAccountSecurityEvaluator securityEvaluator,
        ISudoService sudoService,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _currentUser = currentUser;
        _securityEvaluator = securityEvaluator;
        _sudoService = sudoService;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Evaluates IP allowlist and Sudo step-up security policies before invoking the next pipeline delegate.
    /// </summary>
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct
    )
    {
        var reqNamespace = typeof(TRequest).Namespace ?? string.Empty;
        var isIdentityRequest = reqNamespace.Contains(
            "Identity.Application",
            StringComparison.Ordinal
        );
        var sudoCmd = request as ISovereignSudoProtectedCommand;
        var requiresStrictSudo = sudoCmd is { EnforceStrictStepUp: true };

        if (!isIdentityRequest && !requiresStrictSudo)
            return await next();

        if (_currentUser.Id is not Guid adminId)
        {
            if (requiresStrictSudo)
            {
                return CreateFailureResponse(
                    Error.Unauthorized(
                        ErrorCodes.NotAuthenticated,
                        "Authentication is required for this security operation."
                    )
                );
            }

            return await next();
        }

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

        // General tenant settings endpoints reject deprecated security-policy mutations with
        // Identity.SecurityPolicyMutationForbidden after route/target authorization; avoid demanding
        // Sudo first for a policy mutation those endpoints refuse to perform.
        var deferSudoToGeneralSettingsPolicyFence =
            (
                request is Commands.Tenant.UpdateCurrentTenantSettingsCommand currentSettingsCmd
                && Commands.Tenant.TenantSecurityPolicyMutationHelper.HasSecurityPolicyMutation(
                    currentSettingsCmd
                )
            )
            || (
                request is Commands.Tenant.UpdateTenantSettingsCommand targetSettingsCmd
                && Commands.Tenant.TenantSecurityPolicyMutationHelper.HasSecurityPolicyMutation(
                    targetSettingsCmd
                )
            );

        if (requiresStrictSudo && sudoCmd is not null && !deferSudoToGeneralSettingsPolicyFence)
        {
            var outcome = await _sudoService.ValidateCurrentSessionElevationAsync(
                adminId,
                sudoCmd.StepUpToken,
                ct
            );

            if (!outcome.IsValid)
            {
                return CreateFailureResponse(
                    Error.Forbidden(
                        outcome.FailureCode ?? "Identity.SudoRequired",
                        outcome.FailureMessage
                            ?? "Cryptographic Sudo elevation is required for this security operation."
                    )
                );
            }
        }

        var isSovereignAccountRequest = request is ISovereignSelfAccountRequest;

        using var _ = isSovereignAccountRequest
            ? _rlsElevation?.Begin(
                RlsElevationReason.SovereignSelfAccount,
                $"SovereignAccount.{typeof(TRequest).Name}"
            )
            : null;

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
