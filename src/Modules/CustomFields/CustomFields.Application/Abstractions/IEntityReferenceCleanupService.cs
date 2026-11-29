namespace CustomFields.Application.Abstractions;

/// <summary>
/// Wave 4. Clears <c>EntityReference</c>/<c>UserReference</c> values whose target row is gone — the
/// write half of the reference lifecycle, whose read half (<c>EntityReferenceValueTypeHandler.Project</c>
/// returning the reference rather than null, and <c>IEntityLookupRegistry.ResolveAsync</c> reporting a
/// vanished target distinguishably from an unpermitted one) already exists.
///
/// <para>
/// WHY THIS IS A SERVICE AND NOT INLINE IN THE EVENT HANDLER. There is exactly one correct way to
/// clear a reference — see <see cref="ClearReferencesToAsync"/> — and more than one caller will
/// eventually want it: the delete-event handler that exists today, and an admin-triggered repair over
/// references surfaced in config (design doc §5.3, "surface dangling references in admin config, not
/// at runtime"). Both must null the same two columns together and neither may delete a value row.
/// Keeping that in one place is what stops the second caller from getting it subtly different.
/// </para>
/// </summary>
public interface IEntityReferenceCleanupService
{
    /// <summary>
    /// Nulls the target pair on every <c>CustomFieldValue</c> and <c>EntityFieldValue</c> that points
    /// at <paramref name="entityTypeKey"/>/<paramref name="entityId"/>, and returns how many rows on
    /// each table were changed.
    ///
    /// <para>
    /// CLEARS, NEVER DELETES (design doc §5.3). The value row survives with every other column
    /// intact — its <c>FieldVersionId</c>, its audit stamps, its place in the owner record's value
    /// set. Deleting the row instead would destroy the only evidence that the field was ever filled
    /// in, and this module's whole delete posture is that it does not destroy data it did not create
    /// (the same reason a definition delete refuses when values exist).
    /// </para>
    ///
    /// <para>
    /// BOTH COLUMNS, ALWAYS TOGETHER. Neither piece means anything alone — an id with no key cannot be
    /// dispatched to a module, a key with no id names a table but no row — and
    /// <c>EntityReferenceValueTypeHandler.Project</c> deliberately renders a half-populated pair as
    /// null because a half-reference cannot be resolved, rendered or repaired by anyone. Clearing one
    /// column would manufacture exactly that unusable state.
    /// </para>
    ///
    /// <para>
    /// IDEMPOTENT. Clearing an already-cleared reference is a no-op that reports zero, which is what
    /// makes it safe to drive from an at-least-once outbox with no dedup table.
    /// </para>
    /// </summary>
    /// <param name="entityTypeKey">
    /// The vanished target's registered entity-type key, in the registry's canonical casing. Matched
    /// EXACTLY, which is safe rather than brittle because both sides of the comparison come from
    /// <c>IEntityTypeRegistry</c> and neither is a hand-typed literal: the stored value is
    /// <c>entityType.Key</c> as <c>EntityReferenceValueTypeHandler.Validate</c> resolved it, and the
    /// publisher names the same registered key. A case-insensitive match would need either
    /// <c>ToLower()</c> on the column — which would stop the paired index being usable, on the one
    /// query the index was created for — or a collation assumption that differs across the three
    /// providers this module supports.
    /// </param>
    /// <param name="entityId">The vanished target's id.</param>
    Task<EntityReferenceCleanupResult> ClearReferencesToAsync(
        string entityTypeKey,
        Guid entityId,
        CancellationToken ct
    );
}

/// <summary>
/// How many reference values a single cleanup pass actually cleared, split by table so an operator can
/// see which storage generation held them. Both tables are swept because the module's dual-write
/// cutover left live references possible on either: <c>EntityFieldValue</c> is the current generation
/// and <c>CustomFieldValue</c> the legacy one, and a sweep of only one would silently leave the other's
/// references dangling.
/// </summary>
/// <param name="CustomFieldValuesCleared">Rows cleared on the legacy <c>CustomFieldValues</c> table.</param>
/// <param name="EntityFieldValuesCleared">Rows cleared on the current <c>EntityFieldValues</c> table.</param>
public readonly record struct EntityReferenceCleanupResult(
    int CustomFieldValuesCleared,
    int EntityFieldValuesCleared
)
{
    /// <summary>Total rows cleared across both tables. Zero means nothing pointed at the target.</summary>
    public int Total => CustomFieldValuesCleared + EntityFieldValuesCleared;
}
