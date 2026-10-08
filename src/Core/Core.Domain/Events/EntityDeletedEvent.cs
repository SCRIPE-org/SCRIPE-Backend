namespace Core.Domain.Events;

/// <summary>
/// Wave 4. Raised by an owning module when one of its rows stops being reachable, so that other
/// modules holding a cross-module pointer at that row can react. Today the only subscriber is
/// CustomFields, which uses it to clear <c>EntityReference</c>/<c>UserReference</c> custom-field
/// values â€” the write half of a lifecycle whose read half already exists.
///
/// <para>
/// WHY AN EVENT AND NOT A SWEEPER. The alternative considered was a periodic job walking the
/// <c>(ValueTargetEntityTypeKey, ValueTargetEntityId)</c> index and asking
/// <see cref="Core.Application.Abstractions.IEntityExistenceRegistry"/> whether each target still
/// resolves. That cannot be made both safe and effective, and the reason is tenancy rather than the
/// obvious latency window: every <c>IEntityExistenceChecker</c> resolves through its own module's
/// repository, whose ambient filter is <c>TenantId == null || TenantId == CurrentTenantId</c>, and
/// <c>CurrentTenantId</c> comes from <c>HttpContext</c> â€” which a background job does not have. So in
/// a job every tenant-scoped target reports "does not exist". A sweeper acting on that answer would
/// clear every reference in every tenant; a sweeper failing closed on it would clear nothing. Making
/// the sweeper work would mean giving fourteen modules a tenant-ignoring existence path, which is a
/// deliberate widening of the one filter that keeps tenants apart.
/// </para>
///
/// <para>
/// This event has no such problem BECAUSE OF WHERE IT IS RAISED: inside the deleting request, where
/// the tenant and the caller's delete permission are both real and already enforced. The owning
/// module has decided the row is gone; it is not being asked to prove it a second time from a context
/// that cannot see it.
/// </para>
///
/// <para>
/// DELIVERY IS THE EXISTING OUTBOX, and this is why it is an <see cref="IDomainEvent"/> raised on an
/// aggregate rather than a hand-published call.
/// <c>BaseDbContext.CaptureOutboxMessages</c> already sweeps every tracked
/// <c>IHasDomainEvents</c> aggregate into <c>OutboxMessages</c> BEFORE <c>base.SaveChangesAsync</c>,
/// so the event lands in the same transaction as the delete itself. Either both commit or neither
/// does â€” there is no window in which a row is deleted but nothing was recorded to say so. A
/// publisher that called an event bus directly after <c>SaveChangesAsync</c> would have exactly that
/// window.
/// </para>
///
/// <para>
/// AT-LEAST-ONCE, WHICH IS FINE HERE. <c>OutboxProcessorJob</c> retries up to five times and can
/// deliver a message more than once. No inbox or dedup table is needed for this event because its only
/// consumer is idempotent by construction: clearing a column that is already null changes nothing.
/// Any future subscriber that is NOT idempotent must add its own guard rather than assume exactly-once.
/// </para>
///
/// <para>
/// AN <see cref="IDomainEvent"/>, NOT AN <c>IIntegrationEvent</c>, and the reason is dependency
/// direction rather than preference: <c>IIntegrationEvent</c> lives in Core.Application, which
/// references Core.Domain and not the reverse, so a module's DOMAIN entity cannot raise one. The
/// consequence, stated rather than discovered later: <c>OutboxProcessorJob</c> routes non-integration
/// events through <c>IDomainEventPublisher</c>, which is in-process. In monolith mode â€” the mode this
/// product ships â€” that reaches every module. In a split deployment where CustomFields runs as its own
/// service, this event would need an <c>IIntegrationEvent</c> counterpart re-published at the
/// application layer; the columns would keep their references until then, which the read side already
/// renders honestly rather than as blank.
/// </para>
/// </summary>
/// <param name="EntityTypeKey">
/// The deleted row's registered entity-type key (e.g. "identity.user"), exactly as
/// <c>IEntityTypeRegistry</c> spells it. Subscribers match on this string, so it must be the
/// registry's canonical casing and never a locally-typed literal that could drift from it.
/// </param>
/// <param name="EntityId">The deleted row's own id.</param>
/// <param name="TenantId">
/// The deleted row's tenant, or null for a global row. INFORMATIONAL â€” carried for log correlation
/// and for any future per-tenant policy, and deliberately NOT a filter on the clearing side. Ids here
/// are Guids, so <paramref name="EntityId"/> already identifies exactly one row across every tenant;
/// adding a tenant predicate to the clear could only ever fail to clear a reference that genuinely
/// points at this row, never protect one that does not.
/// </param>
/// <param name="WasSoftDeleted">
/// True when the row was soft-deleted rather than physically removed. Recorded because it is the
/// common case and because it explains an otherwise surprising consequence: every
/// <c>IEntityLookupProvider</c> reads through its module's soft-delete-filtered repository, so a
/// soft-deleted row is already unreachable to a reference and is therefore correctly treated as gone.
/// Subscribers should NOT branch on this to keep a reference alive â€” a row an admin cannot see is not
/// a row a reference may resolve to.
/// </param>
/// <summary>
/// Represents the EntityDeletedEvent type.
/// </summary>
public sealed record EntityDeletedEvent(
    string EntityTypeKey,
    Guid EntityId,
    Guid? TenantId,
    bool WasSoftDeleted = true
) : DomainEvent;
