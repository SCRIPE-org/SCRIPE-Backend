using Core.Application.Abstractions;

namespace Core.Infrastructure.Features;

/// <summary>
/// No-op implementation of IQuotaCounterService.
/// Used when the Entitlements module is not deployed.
/// All reservations succeed, all operations are no-ops.
/// </summary>
public class NoOpQuotaCounterService : IQuotaCounterService
{
    public Task<bool> TryReserveSlotAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    ) => Task.FromResult(true);

    public Task ConfirmReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    ) => Task.CompletedTask;

    public Task ReleaseReservationAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    ) => Task.CompletedTask;

    public Task IncrementUsedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    ) => Task.CompletedTask;

    public Task DecrementUsedAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    ) => Task.CompletedTask;

    /// <summary>No quota regime is deployed, so there is nothing to reconcile. False, not true:
    /// nothing was applied, and a caller logging its sweep results should not be told otherwise.</summary>
    public Task<bool> ReconcileAsync(
        Guid tenantId,
        string resourceType,
        int used,
        int reserved,
        DateTime periodStartUtc,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    public Task<QuotaPoolStatus?> GetPoolStatusAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    ) => Task.FromResult<QuotaPoolStatus?>(null);
}
