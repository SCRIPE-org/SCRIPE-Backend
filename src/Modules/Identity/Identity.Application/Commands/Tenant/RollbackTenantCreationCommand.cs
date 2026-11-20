using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Internal compensating command — NOT exposed via any controller endpoint.
/// Sent directly by <c>TenantsController.CreateTenant</c> when the post-creation
/// edition-assignment step fails, so the request never leaves behind a tenant
/// with no subscription (and therefore no features/permissions/quotas resolved).
/// Soft-deletes the tenant and everything auto-created for it moments earlier
/// (admin, roles, domain, tenant-permission rows) and reverses the quota counters
/// that were incremented during creation. Idempotent: a missing/already-deleted
/// tenant is treated as a no-op success.
/// </summary>
public sealed record RollbackTenantCreationCommand(string TenantId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when tenant creation is rolled back.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Tenant:", "TenantDomains:", "Admin:", "Roles:", "Permissions:"];
}
