using Core.Application.Events;
using Core.Domain.Events;
using CustomFields.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.EventHandlers;

/// <summary>
/// Wave 4. CustomFields' half of the reference lifecycle: when an owning module reports one of its
/// rows deleted, clear the <c>EntityReference</c>/<c>UserReference</c> values that pointed at it.
///
/// <para>
/// This is the subscriber that <c>EntityReferenceValueTypeHandler</c>'s doc comment describes in
/// full, under "WHAT A READ RETURNS WHEN THE TARGET IS GONE". The read
/// side does not change and must not: <c>Project</c> still returns a populated reference rather than
/// null, and <c>IEntityLookupRegistry.ResolveAsync</c> still reports a vanished target as NotFound
/// distinguishably from a Forbidden. Those exist for the window BEFORE this handler runs, and for
/// every entity type whose module does not publish yet — which is most of them. Clearing eagerly here
/// does not make the tombstone path dead code; it shortens how long a reference spends on it.
/// </para>
///
/// <para>
/// WHY THIS HANDLER DOES ALMOST NOTHING. It has no filter on entity-type key, no check that the type
/// is registered, and no existence verification. Each omission is deliberate:
/// </para>
///
/// <list type="bullet">
///   <item><b>No key filter.</b> The clearing query is keyed on the pair itself, so an event for a
///         type nobody references matches zero rows and costs one indexed lookup. Maintaining a list
///         here of "types CustomFields cares about" would be a second copy of the entity-type
///         registry, and the copy would rot the first time a module gained a reference target.</item>
///   <item><b>No registration check.</b> A value can only hold a key that
///         <c>EntityReferenceValueTypeHandler.Validate</c> resolved through the registry. An
///         unregistered key therefore cannot be in the columns, so checking would refuse events that
///         were already going to match nothing.</item>
///   <item><b>No existence re-verification.</b> The owning module has already decided the row is
///         gone, in a request that held the caller's delete permission and the right tenant. Asking
///         again from here would mean asking from a background scope that cannot see tenant data —
///         precisely the failure that rules out a periodic sweeper (see
///         <see cref="EntityDeletedEvent"/>).</item>
/// </list>
///
/// <para>
/// FAILURES ARE LET THROUGH, not swallowed. A throw here leaves the outbox message unprocessed and
/// <c>OutboxProcessorJob</c> retries it up to five times before dead-lettering it with the error
/// recorded on the row. Catching and logging instead would mark the message processed and lose the
/// only record that these references were never cleared — and because the clear is idempotent, a retry
/// costs nothing and can safely repeat work a partial failure already did.
/// </para>
/// </summary>
public sealed class EntityDeletedEventHandler(
    IEntityReferenceCleanupService cleanup,
    ILogger<EntityDeletedEventHandler> logger
) : IDomainEventHandler<EntityDeletedEvent>
{
    public async Task Handle(
        DomainEventNotification<EntityDeletedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var domainEvent = notification.Event;
        var result = await cleanup.ClearReferencesToAsync(
            domainEvent.EntityTypeKey,
            domainEvent.EntityId,
            cancellationToken
        );

        if (result.Total == 0)
        {
            // Logged at Debug, not Information: the great majority of deletes in the system are of
            // rows no custom field ever referenced, and an Information line per delete would bury the
            // ones that actually cleared something.
            logger.LogDebug(
                "No custom-field references pointed at deleted {EntityTypeKey}/{EntityId} (tenant {TenantId}).",
                domainEvent.EntityTypeKey,
                domainEvent.EntityId,
                domainEvent.TenantId
            );
            return;
        }

        logger.LogInformation(
            "Cleared {Count} custom-field reference(s) after {EntityTypeKey}/{EntityId} was deleted "
                + "(tenant {TenantId}, soft-deleted: {WasSoftDeleted}).",
            result.Total,
            domainEvent.EntityTypeKey,
            domainEvent.EntityId,
            domainEvent.TenantId,
            domainEvent.WasSoftDeleted
        );
    }
}
