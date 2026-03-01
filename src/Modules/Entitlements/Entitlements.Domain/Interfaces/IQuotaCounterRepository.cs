using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for QuotaCounter — supports atomic reservation pattern and pooled quota checks.
/// </summary>
public interface IQuotaCounterRepository
{
    /// <summary>Gets the counter for a specific tenant and resource type.</summary>
    Task<QuotaCounter?> GetAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>Gets all counters for a tenant (all resource types).</summary>
    Task<IReadOnlyList<QuotaCounter>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the total pool usage (SUM of Used + Reserved) across all tenants sharing the same pool root.
    /// </summary>
    Task<int> GetPoolUsageAsync(
        Guid poolRootTenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Atomically reserves one slot if quota allows.
    /// Checks both per-tenant limit AND pooled limit (if applicable).
    /// Returns true if reserved, false if quota full.
    /// </summary>
    Task<bool> TryReserveSlotAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Confirms a reservation after the resource was successfully created.
    /// Decrements Reserved, increments Used.
    /// </summary>
    Task ConfirmReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Releases a reservation if the create failed (rollback).
    /// Decrements Reserved only.
    /// </summary>
    Task ReleaseReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Increments Used count directly (for cases where reservation isn't used).
    /// </summary>
    Task IncrementUsedAsync(Guid tenantId, string resourceType, CancellationToken ct = default);

    /// <summary>
    /// Decrements Used count (on resource deletion).
    /// </summary>
    Task DecrementUsedAsync(Guid tenantId, string resourceType, CancellationToken ct = default);

    /// <summary>
    /// Creates or updates a counter row.
    /// </summary>
    Task UpsertAsync(QuotaCounter counter, CancellationToken ct = default);

    /// <summary>
    /// Corrects the Used count from the actual source-of-truth count.
    /// Used by the reconciliation job to self-heal any drift.
    /// </summary>
    Task ReconcileFromSourceAsync(
        Guid tenantId,
        string resourceType,
        int actualCount,
        CancellationToken ct = default
    );
}
