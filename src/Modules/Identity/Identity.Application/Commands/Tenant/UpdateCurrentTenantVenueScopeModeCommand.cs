using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Enums;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Dedicated governed command updating <c>TenantSettings.VenueOperatorScopeMode</c> (<c>CUST-081</c>).
/// Strictly enforces <c>tenant_security_policy.update</c>, Sudo elevation, <c>!IsImpersonating</c>,
/// <c>RowVersion</c> concurrency, and durable security audit logging via <see cref="TenantSecurityPolicyMutationHelper"/>.
/// </summary>
public sealed record UpdateCurrentTenantVenueScopeModeCommand(
    VenueOperatorScopeMode? VenueOperatorScopeMode,
    byte[]? RowVersion = null,
    string? StepUpToken = null
)
    : ICommand<TenantVenueScopeModeDto>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <summary>Feature key gating tenant settings configuration.</summary>
    public string RequiredFeatureName => "Tenancy.Settings.Enabled";

    /// <summary>Enforces strict Sudo elevation matching <c>VETO-825-01</c> / <c>VETO-825-06</c>.</summary>
    public bool EnforceStrictStepUp => true;

    /// <summary>Idempotency key for deduplicating duplicate mutations.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Cache prefixes invalidated when operational scope mode changes.</summary>
    public string[] CachePrefixesToInvalidate => ["Tenant:", "TenantSettings:", "SecurityPolicy:"];
}
