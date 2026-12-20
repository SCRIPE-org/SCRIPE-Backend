using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/plan/actions.
/// Supports rotating the 6-digit Support Verification PIN or submitting an access/upgrade request.
/// </summary>
/// <param name="Payload">Plan action request payload.</param>
public sealed record CreateAccountPlanActionCommand(CreateAccountPlanActionRequest Payload)
    : ICommand<AccountPlanDto>,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSudoProtectedCommand,
        ISovereignSelfAccountRequest
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp =>
        string.Equals(Payload?.ActionType, "RotateSupportPin", StringComparison.OrdinalIgnoreCase);

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when account plan metadata or PIN rotates.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountPlan:", "AccountContext:"];
}
