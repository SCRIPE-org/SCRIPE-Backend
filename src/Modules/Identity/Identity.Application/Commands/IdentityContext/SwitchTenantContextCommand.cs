using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.IdentityContext;

/// <summary>
/// Validates that the calling admin has an active TenantMembership for the target tenant, then
/// publishes TenantContextSwitchedEvent for audit purposes. This does not itself change request
/// routing — the actual effective-tenant resolution for the *next* request still goes through the
/// existing X-Tenant-Context header / ICurrentUser.EffectiveTenantId mechanism. This command exists
/// so a membership-based switch (as opposed to a system-admin drill-down) is validated and audited.
/// </summary>
public sealed record SwitchTenantContextCommand(string TargetTenantId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when the tenant context is switched.</summary>
    public string[] CachePrefixesToInvalidate => ["AuthorizedNavigation:", "Admin:", "Tenant:"];
}
