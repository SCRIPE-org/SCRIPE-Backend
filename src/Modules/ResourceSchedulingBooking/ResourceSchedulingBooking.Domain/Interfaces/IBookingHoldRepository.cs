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

    /// <summary>
    /// VEN-11A.2 — T06's CAS transition, the mirror of <see cref="TryExpireAsync"/>:
    /// <c>UPDATE ... SET Status = Converted WHERE Id=@holdId AND TenantId=@tenantId
    /// AND Status = Active AND ExpiresAtUtc &gt; @nowUtc</c>. Returns 0 when the hold already left
    /// <see cref="BookingHoldStatus.Active"/>, or when it has reached its expiry instant even if the
    /// expiry sweep has not processed it yet. The caller must treat either result as a lost race and
    /// abandon, never retry.
    ///
    /// This is confirmation's linearization point (D-24), and it does more than mark the hold done:
    /// <c>BookingHoldExpiryJob</c> releases a hold's bucket capacity BEFORE it inspects the
    /// reservation, and treats a reservation that is no longer <c>Held</c> as a logged warning rather
    /// than an abort. This CAS is therefore the only thing preventing the expiry job from releasing
    /// the capacity of a live confirmed booking.
    /// </summary>
    Task<int> TryConvertAsync(
        Guid tenantId, Guid holdId, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>T13's Active -> Released CAS. The hold is the interlock with the expiry job for a
    /// Held reservation cancellation; a losing caller must abandon its whole transaction.</summary>
    Task<int> TryReleaseAsync(Guid tenantId, Guid holdId, CancellationToken ct = default);

    /// <summary>
    /// VEN-11B.2. Counts a tenant's live holds — the source of truth for reserved quota.
    ///
    /// Deliberately counts every <see cref="BookingHoldStatus.Active"/> hold, INCLUDING ones already
    /// past <c>ExpiresAtUtc</c> that the expiry sweep has not yet taken. Those still consume capacity
    /// in their buckets, so excluding them would free the quota slot before the capacity behind it
    /// was released, and a reserve could then be granted against capacity that is not available.
    ///
    /// Filter-bypassing with an explicit tenant, as the sweep runs with no ambient tenant (R-04).
    /// </summary>
    Task<int> CountActiveForTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Tenants with any hold activity — the other half of the sweep work list. Discovery includes
    /// resolved holds: if an expiry/release committed in RSB but its cross-module quota release
    /// failed, no active hold remains to discover even though <c>Reserved</c> must be repaired to
    /// zero. The authoritative count itself still includes only Active rows.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetDistinctTenantIdsWithActivityAsync(CancellationToken ct = default);

    /// <summary>
    /// The single <see cref="BookingHoldStatus.Active"/> hold for a reservation, or null when none
    /// remains active. This deliberately does not interpret wall-clock expiry: an expired-but-unswept
    /// hold is still Active and still consumes capacity/quota until the expiry job wins its CAS.
    /// Commands that require a live hold must put the expiry boundary in their own atomic update.
    /// Ambient-filtered — this serves request-scoped command handlers, not the background job.
    /// </summary>
    Task<Entity?> GetActiveByReservationIdAsync(Guid reservationId, CancellationToken ct = default);

    /// <summary>Paged bookingHolds, optionally scoped to one reservation (the natural filter — a BookingHold references its owning Reservation by id and has no ResourceId of its own).</summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page, int pageSize, Guid? reservationId = null, CancellationToken ct = default);
}
