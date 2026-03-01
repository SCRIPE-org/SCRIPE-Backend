namespace Core.Application.Abstractions;

/// <summary>
/// Abstraction for quota counter operations (reserve/confirm/release/increment/decrement).
/// Lives in Core so that Identity module can use it without importing Entitlements.
///
/// Default implementation (NoOpQuotaCounterService) is a pass-through that always
/// succeeds, so the system works identically when the Entitlements module is not deployed.
///
/// When Entitlements IS deployed, it registers its real implementation that backs
/// operations against the QuotaCounter table.
/// </summary>
public interface IQuotaCounterService
{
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
    /// </summary>
    Task ConfirmReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );

    /// <summary>
    /// Releases a reservation if the create failed (rollback).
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
    /// Gets pool usage and limits for a tenant (for dashboard display).
    /// Returns null values if pooling is not configured.
    /// </summary>
    Task<QuotaPoolStatus?> GetPoolStatusAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    );
}

/// <summary>
/// Pool status for a single resource type.
/// </summary>
public record QuotaPoolStatus(int PoolUsed, int PoolMax);
