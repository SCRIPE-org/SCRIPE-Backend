namespace Core.Application.Abstractions;

/// <summary>
/// Answers one question: may the current caller read this specific row of this registered entity
/// type?
///
/// <para>
/// The companion to <see cref="IEntityLookupRegistry"/>, which answers the same question for a
/// whole page of rows. Both exist so that a module holding a REFERENCE to another module's record
/// can enforce the referenced record's own read rules without reimplementing them — and without
/// taking a dependency on the owning module.
/// </para>
///
/// <para>
/// Nothing new is invented here. The three things a decision needs already exist and this composes
/// them: <see cref="IEntityTypeRegistry"/> maps an entity-type key to the permission resource that
/// guards its data, <see cref="ICurrentUser"/> holds the caller's permissions, and
/// <see cref="IEntityExistenceRegistry"/> resolves the row through the owning module's own
/// tenant-filtered DbContext. Fourteen modules already implement the existence checker, so this
/// works for every registered entity type on day one with no per-module work.
/// </para>
///
/// <para>
/// This is exactly as strict as the target's own list endpoint — coarse permission plus the ambient
/// tenant filter — and no stricter. It deliberately does not consult scope overrides
/// (<c>hierarchy</c>, <c>all_tenants</c>, <c>ScopeGrant</c>), because no read path in this product
/// honours them today; doing so here would make a referencing module MORE permissive than the
/// module that owns the record.
/// </para>
///
/// <para>
/// FAILS CLOSED, and note that it cannot do otherwise by accident: an unregistered key has no
/// permission resource to check, and an entity type with no registered existence checker cannot
/// resolve a row, so both answer false. The one thing that would break that is inverting a return,
/// which is what the tests pin.
/// </para>
/// </summary>
public interface IEntityReadAuthorizer
{
    /// <summary>
    /// True only when the entity type is registered, the caller holds
    /// <c>{PermissionResource}.view</c> for it, and the row resolves through the owning module's
    /// tenant-filtered context.
    ///
    /// <para>
    /// A caller can never distinguish "does not exist", "exists in another tenant", and "exists but
    /// you may not read it" — all three are a plain false. That is deliberate: a distinguishable
    /// answer turns any reference-holding endpoint into an existence oracle for records in other
    /// tenants.
    /// </para>
    /// </summary>
    Task<bool> CanReadAsync(string entityTypeKey, Guid entityId, CancellationToken ct = default);

    /// <summary>
    /// Why a <see cref="CanReadAsync"/> call would fail, for logging and diagnostics only.
    ///
    /// <para>
    /// Never surface this to a caller — the whole point of the flat false above is that the reasons
    /// are indistinguishable from outside. It exists because the difference between "this admin
    /// lacks a permission" and "this deployment has no checker for that entity type" is the
    /// difference between a provisioning fix and a composition bug, and an operator staring at a
    /// 404 cannot tell them apart otherwise.
    /// </para>
    /// </summary>
    Task<EntityReadDenialReason> ExplainAsync(
        string entityTypeKey,
        Guid entityId,
        CancellationToken ct = default
    );
}

/// <summary>Diagnostic outcome of an <see cref="IEntityReadAuthorizer"/> decision.</summary>
/// <summary>
/// Represents the EntityReadDenialReason type.
/// </summary>
public enum EntityReadDenialReason
{
    /// <summary>Not a denial — the caller may read the row.</summary>
    Allowed = 0,

    /// <summary>The entity-type key is blank, or not registered in <see cref="IEntityTypeRegistry"/>.</summary>
    UnknownEntityType = 1,

    /// <summary>The caller does not hold the entity type's own view permission.</summary>
    MissingPermission = 2,

    /// <summary>
    /// The entity type is registered but no module in this deployment can resolve it — a
    /// composition problem, not a caller problem. Distinct from
    /// <see cref="NotFoundOrForeignTenant"/> precisely so an operator can tell a split-deployment
    /// gap from a genuine miss.
    /// </summary>
    NoCheckerRegistered = 3,

    /// <summary>The row does not exist, or belongs to a tenant this caller cannot see.</summary>
    NotFoundOrForeignTenant = 4,
}
