using CustomFields.Application.Abstractions;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Infrastructure.Services;

/// <summary>
/// Wave 4. The one implementation of <see cref="IEntityReferenceCleanupService"/>: nulls the target
/// pair on both value tables for references pointing at a row that is gone.
///
/// <para>
/// TWO TABLES, AND ONLY TWO. <c>FieldValueSnapshot</c> also holds prior reference values, but is
/// deliberately not swept: it stores them inside <c>PriorStateJson</c> rather than in queryable target
/// columns, so the paired index cannot reach them and a sweep would mean parsing every snapshot's
/// JSON. It needs no sweep anyway — a snapshot is a short-retention rollback artefact that
/// <c>FieldValueSnapshotPurgeJob</c> physically deletes at its expiry, so a stale reference inside one
/// leaves on its own clock and is never a live read path in the meantime.
/// </para>
/// </summary>
public sealed class EntityReferenceCleanupService(
    CustomFieldsDbContext context,
    ILogger<EntityReferenceCleanupService> logger
) : IEntityReferenceCleanupService
{
    public async Task<EntityReferenceCleanupResult> ClearReferencesToAsync(
        string entityTypeKey,
        Guid entityId,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(entityTypeKey) || entityId == Guid.Empty)
        {
            // A blank key or an empty id cannot identify a target, and the paired predicate below
            // would match rows this method has no business touching (a blank key matches nothing
            // today, but Guid.Empty is a real value a corrupt row could hold). Refuse rather than
            // run: there is no clearing that could be correct here.
            return new EntityReferenceCleanupResult(0, 0);
        }

        // IgnoreQueryFilters is LOAD-BEARING, not defensive, and this is the single most important
        // line in the file. This service's live caller is the delete-event handler, which runs from
        // OutboxProcessorJob — a background scope with no HttpContext, therefore no ICurrentUser
        // tenant, therefore an ambient filter of (TenantId == null || TenantId == null). Without
        // IgnoreQueryFilters the query would match only global rows and the service would report a
        // clean, successful, entirely fictional zero for every real tenant's references. That is the
        // same reason FieldValueSnapshotPurgeJob states for its own IgnoreQueryFilters, and the same
        // hazard that rules out driving this from a periodic existence sweep at all
        // (EntityDeletedEvent's doc comment).
        //
        // It also lifts the soft-delete filter, which is wanted here: a soft-deleted value row still
        // holds a pointer at a row that no longer exists, and leaving it stale would hand a stale
        // reference back to anyone who later restores it.
        //
        // No tenant predicate accompanies this, deliberately. entityId is a Guid and so already
        // identifies exactly one row across every tenant; a tenant predicate could only ever fail to
        // clear a reference that genuinely points at the deleted row. See EntityDeletedEvent's
        // TenantId parameter.
        // Relational providers run an atomic conditional ExecuteUpdateAsync so a concurrent write
        // replacing target A with live target B between read and save can never be overwritten with
        // null (EntityFieldValue.ConcurrencyStamp is set once on insert and CustomFieldValue has no
        // target-pair token). Non-relational providers (EF InMemory unit tests) do not support
        // ExecuteUpdateAsync and keep the tracked update path.
        int customFieldValuesCleared;
        int entityFieldValuesCleared;

        if (context.Database.IsRelational())
        {
            if (context.Database.CurrentTransaction is not null)
            {
                (customFieldValuesCleared, entityFieldValuesCleared) =
                    await ExecuteRelationalClearAsync(entityTypeKey, entityId, ct);
            }
            else
            {
                var strategy = context.Database.CreateExecutionStrategy();
                (customFieldValuesCleared, entityFieldValuesCleared) = await strategy.ExecuteAsync(
                    async () =>
                    {
                        await using var transaction = await context.Database.BeginTransactionAsync(
                            ct
                        );
                        var cleared = await ExecuteRelationalClearAsync(
                            entityTypeKey,
                            entityId,
                            ct
                        );
                        await transaction.CommitAsync(ct);
                        return cleared;
                    }
                );
            }
        }
        else
        {
            var customFieldValues = await context
                .CustomFieldValues.IgnoreQueryFilters()
                .Where(v =>
                    v.ValueTargetEntityTypeKey == entityTypeKey && v.ValueTargetEntityId == entityId
                )
                .ToListAsync(ct);

            var entityFieldValues = await context
                .EntityFieldValues.IgnoreQueryFilters()
                .Where(v =>
                    v.ValueTargetEntityTypeKey == entityTypeKey && v.ValueTargetEntityId == entityId
                )
                .ToListAsync(ct);

            if (customFieldValues.Count == 0 && entityFieldValues.Count == 0)
            {
                return new EntityReferenceCleanupResult(0, 0);
            }

            foreach (var value in customFieldValues)
            {
                // Both columns, in the same pass, unconditionally. Never one without the other — a
                // half-cleared pair is the one state Project cannot render and no caller can repair.
                value.ValueTargetEntityTypeKey = null;
                value.ValueTargetEntityId = null;
            }

            foreach (var value in entityFieldValues)
            {
                value.ValueTargetEntityTypeKey = null;
                value.ValueTargetEntityId = null;
            }

            // No Remove/RemoveRange anywhere in this method, by design (§5.3): the value row keeps
            // its FieldVersionId, its audit trail and its place in the owner's value set.
            await context.SaveChangesAsync(ct);

            customFieldValuesCleared = customFieldValues.Count;
            entityFieldValuesCleared = entityFieldValues.Count;
        }

        if (customFieldValuesCleared == 0 && entityFieldValuesCleared == 0)
        {
            return new EntityReferenceCleanupResult(0, 0);
        }

        var result = new EntityReferenceCleanupResult(
            customFieldValuesCleared,
            entityFieldValuesCleared
        );

        logger.LogInformation(
            "Cleared {Total} custom-field reference(s) to deleted {EntityTypeKey}/{EntityId} "
                + "({CustomFieldValues} legacy, {EntityFieldValues} current). Value rows retained; only the target pair was nulled.",
            result.Total,
            entityTypeKey,
            entityId,
            result.CustomFieldValuesCleared,
            result.EntityFieldValuesCleared
        );

        return result;
    }

    private async Task<(
        int CustomFieldValuesCleared,
        int EntityFieldValuesCleared
    )> ExecuteRelationalClearAsync(string entityTypeKey, Guid entityId, CancellationToken ct)
    {
        var customFieldValuesCleared = await context
            .CustomFieldValues.IgnoreQueryFilters()
            .Where(v =>
                v.ValueTargetEntityTypeKey == entityTypeKey && v.ValueTargetEntityId == entityId
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(v => v.ValueTargetEntityTypeKey, (string?)null)
                        .SetProperty(v => v.ValueTargetEntityId, (Guid?)null),
                ct
            );

        var entityFieldValuesCleared = await context
            .EntityFieldValues.IgnoreQueryFilters()
            .Where(v =>
                v.ValueTargetEntityTypeKey == entityTypeKey && v.ValueTargetEntityId == entityId
            )
            .ExecuteUpdateAsync(
                setters =>
                    setters
                        .SetProperty(v => v.ValueTargetEntityTypeKey, (string?)null)
                        .SetProperty(v => v.ValueTargetEntityId, (Guid?)null),
                ct
            );

        return (customFieldValuesCleared, entityFieldValuesCleared);
    }
}
