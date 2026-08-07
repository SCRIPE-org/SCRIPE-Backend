using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Interfaces;

using Entity = Entities.BookingHold;

/// <summary>BookingHold repository interface.</summary>
public interface IBookingHoldRepository : IRepository<Entity, Guid>
{
    /// <summary>The hold created under this idempotency key for the tenant, if one exists (ambient query filter scopes this). Unique per (TenantId, IdempotencyKey) — Test/Security/Migration Matrix §5.4.</summary>
    Task<Entity?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken ct = default);

    /// <summary>
    /// Distinct tenant ids with at least one <see cref="BookingHoldStatus.Active"/> hold whose
    /// <see cref="Entity.ExpiresAtUtc"/> is at or before <paramref name="nowUtc"/> — the
    /// hold-expiry job's tenant-discovery step (R-04: the job runs with no ambient tenant, so it
    /// must bypass the tenant filter explicitly and loop tenants explicitly rather than rely on
    /// the ambient filter, which would silently collapse to "TenantId == null" and skip every real
    /// tenant — see SCRIPE_Wave_2B_Risk_Dependency_and_Carryover_Register.md R-04 and
    /// SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-4/WebhookRetryJob for the prior-damage
    /// precedent this mirrors).
    /// </summary>
    Task<IReadOnlyList<Guid>> GetDistinctTenantIdsWithExpiredActiveHoldsAsync(
        DateTime nowUtc, CancellationToken ct = default);

    /// <summary>
    /// Every <see cref="BookingHoldStatus.Active"/> hold for <paramref name="tenantId"/> whose
    /// <see cref="Entity.ExpiresAtUtc"/> is at or before <paramref name="nowUtc"/> — candidates for
    /// the hold-expiry job to attempt releasing. Bypasses the tenant filter explicitly (R-04); the
    /// explicit <paramref name="tenantId"/> predicate is what actually scopes the result, matching
    /// the per-tenant loop the job drives this with.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetExpiredActiveHoldsForTenantAsync(
        Guid tenantId, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>
    /// The D-24 CAS transition for hold expiry:
    /// <c>UPDATE ... SET Status = Expired WHERE Id=@holdId AND TenantId=@tenantId AND Status = Active</c>.
    /// Executes immediately against the database (bypassing the change tracker and the tenant
    /// filter) so the caller observes the true row count. Returns 0 when the hold already advanced
    /// concurrently (converted, released, or expired by another job instance) — per D-24, that
    /// means "take no action", never retry and never force the transition.
    /// </summary>
    Task<int> TryExpireAsync(Guid tenantId, Guid holdId, CancellationToken ct = default);

    /// <summary>Paged bookingHolds, optionally scoped to one reservation (the natural filter — a BookingHold references its owning Reservation by id and has no ResourceId of its own).</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, Guid? reservationId = null, CancellationToken ct = default);
}
