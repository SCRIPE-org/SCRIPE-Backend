using Core.Application.Common;
using Core.Application.Localization;

namespace Core.Application.Abstractions;

/// <summary>
/// One selectable row in a cross-module entity picker.
///
/// Deliberately the smallest projection that lets a human tell two same-named rows apart, and
/// deliberately NARROWER than the owning module's own list endpoint. A picker needs a label and a
/// disambiguator; it does not need email, date of birth, or whether the person is a minor. A
/// projection may always be narrower than its source — never wider — so new fields are added here
/// only when a picker genuinely cannot function without them.
///
/// Never an owning-module entity: no <c>StaffMember</c>, no <c>PartyPerson</c>, no EF navigation and
/// no repository crosses this boundary, exactly as with <see cref="StaffSummary"/> and
/// <see cref="PartySummary"/>.
/// </summary>
/// <param name="Id">The row's own identifier, as the owning module knows it.</param>
/// <param name="DisplayName">Primary label. Never null or blank — a provider that cannot build one falls back to the id.</param>
/// <param name="Secondary">
/// Optional disambiguator shown beneath the label (a job title, a code). Providers must not put PII
/// here that the picker does not need in order to work.
/// </param>
/// <param name="IsActive">
/// False for a row that still exists and is still selectable but is dormant (a departed staff
/// member kept for historical assignments). A picker may grey it out. Soft-deleted rows are not
/// returned at all, so this never means "deleted".
/// </param>
public sealed record EntityLookupItem(Guid Id, string DisplayName, string? Secondary, bool IsActive);

/// <summary>
/// A page request against one registered entity type.
/// </summary>
/// <param name="EntityTypeKey">A key registered in <see cref="IEntityTypeRegistry"/>, e.g. "hrms.staff-member".</param>
/// <param name="Search">Free-text filter, provider-defined which columns it matches. Null or blank means unfiltered.</param>
/// <param name="Page">1-based. Values below 1 are clamped by <see cref="PagedResult{T}"/>.</param>
/// <param name="PageSize">Clamped to <see cref="PagedResult{T}.MaxPageSize"/> by <see cref="PagedResult{T}"/>.</param>
public sealed record EntityLookupRequest(string EntityTypeKey, string? Search, int Page, int PageSize);

/// <summary>
/// Implemented by each module to make its own entity types selectable from another module's picker.
///
/// The implementing module MUST read through its own ordinary repository, so the ambient tenant
/// query filter and the soft-delete filter apply exactly as they do on that module's own list
/// endpoint. A provider that reaches around its repository — raw SQL, <c>IgnoreQueryFilters</c>, a
/// second DbContext — silently makes the picker broader than the screen it mirrors, which is the one
/// failure this seam exists to prevent.
///
/// A provider does NOT check permissions. <see cref="IEntityLookupRegistry"/> enforces the entity
/// type's own permission resource once, centrally, before it dispatches here — so a provider cannot
/// forget to, and six pickers cannot each get it subtly different.
///
/// Registered per module as <c>AddScoped&lt;IEntityLookupProvider, XLookupProvider&gt;()</c>, the same
/// discovery pattern as <see cref="IEntityExistenceChecker"/>.
/// </summary>
public interface IEntityLookupProvider
{
    /// <summary>The entity-type key(s) this provider can answer for. Must be keys registered via <see cref="IEntityTypeCatalog"/>.</summary>
    IReadOnlyList<string> HandledKeys { get; }

    /// <summary>
    /// One page of selectable rows. Ordering must be stable across calls — an unstable order makes
    /// page 2 of a paged picker return rows the caller already saw on page 1.
    /// </summary>
    Task<PagedResult<EntityLookupItem>> SearchAsync(EntityLookupRequest request, CancellationToken ct);

    /// <summary>
    /// The single row behind an id a picker already stored, projected exactly as
    /// <see cref="SearchAsync"/> would have projected it — so a reference renders the same label the
    /// user picked it by.
    ///
    /// <para>
    /// MUST read through the same repository <see cref="SearchAsync"/> does, for the same reason: the
    /// ambient tenant filter and the soft-delete filter have to apply identically, or a row that the
    /// picker refuses to offer would still resolve to a name once someone held its id. A provider
    /// that reaches around its repository here reintroduces exactly the leak the paged path is
    /// careful to avoid, and does it on the quieter path where nobody is looking.
    /// </para>
    ///
    /// <para>
    /// Returns null when the row does not resolve — deleted, soft-deleted, or belonging to another
    /// tenant. Those three are deliberately one answer, not three: see
    /// <see cref="IEntityLookupRegistry.ResolveAsync"/> for why that particular merge is the one that
    /// must survive, and which distinction is allowed to be visible.
    /// </para>
    /// </summary>
    Task<EntityLookupItem?> ResolveAsync(string entityTypeKey, Guid entityId, CancellationToken ct);
}

/// <summary>
/// Dispatches a picker's search to the module that owns the entity type, having first re-applied
/// that entity type's own read permission.
///
/// This is the seam that lets one module offer a picker over another module's rows without
/// duplicating — or weakening — the target's read authorization. The full authorization a caller
/// passes through is:
///
/// <list type="number">
///   <item>the entity type must be registered in <see cref="IEntityTypeRegistry"/>;</item>
///   <item>the caller must hold <c>{PermissionResource}.view</c> for that entity type;</item>
///   <item>the provider reads through the owning module's repository, so the ambient tenant filter
///         and the soft-delete filter apply.</item>
/// </list>
///
/// Which is exactly what the target's own list endpoint enforces, and therefore exactly as strict —
/// no looser, and no stricter in a way that would make the picker disagree with the screen it
/// mirrors.
///
/// <para>
/// DENY BY DEFAULT, and note how this differs from <see cref="IEntityExistenceRegistry"/>. That one
/// returns <c>false</c> for an unhandled key, because false is the closed answer to "does this
/// exist". Here the closed answer cannot be an empty page: a picker rendering zero rows tells an
/// admin "there are no staff members", which is a false statement that looks like a normal result.
/// So an unregistered key, a missing provider, or a caller without the permission each return a
/// failed <see cref="Result{T}"/> that a UI must surface, never an empty page it would quietly draw.
/// </para>
/// </summary>
public interface IEntityLookupRegistry
{
    Task<Result<PagedResult<EntityLookupItem>>> SearchAsync(EntityLookupRequest request, CancellationToken ct);

    /// <summary>
    /// Resolves ONE already-stored reference to the row it points at, through the identical four
    /// gates <see cref="SearchAsync"/> runs: registered type, the target type's own
    /// <c>{PermissionResource}.view</c>, a live provider, and the owning module's tenant- and
    /// soft-delete-filtered repository. Nothing about this being a "display-only" read relaxes any of
    /// them — a display name is data belonging to the target module, and the fact that the caller
    /// already holds the id is not a permission.
    ///
    /// <para>
    /// WHAT THE FAILURES DISTINGUISH, and why this differs from
    /// <see cref="IEntityReadAuthorizer.CanReadAsync"/>'s flat false. That method answers about an
    /// id the CALLER NAMED, so distinguishing its denial reasons would turn it into an existence
    /// oracle for other tenants' rows, and it therefore collapses all four into false. Here the
    /// reasons are surfaced as distinct <see cref="Error"/> codes, with one merge preserved:
    /// </para>
    ///
    /// <list type="bullet">
    ///   <item><see cref="ErrorCodes.UnknownEntityType"/> — the key is not registered. A deployment
    ///         or configuration fact about this installation, revealing nothing about any row.</item>
    ///   <item><see cref="ErrorCodes.Forbidden"/> — the caller lacks the target type's view
    ///         permission. Self-knowable: it describes the caller's own role, not the target's
    ///         existence, and the caller learns nothing they could not learn by reading their own
    ///         permission set.</item>
    ///   <item><see cref="ErrorCodes.ModuleDependencyUnavailable"/> — no provider is composed into
    ///         this host. Again a deployment fact, and one an operator has to be able to see.</item>
    ///   <item><see cref="ErrorCodes.NotFound"/> — THE MERGED ONE. Deleted, soft-deleted, and
    ///         belonging to another tenant are one indistinguishable answer, exactly as
    ///         <see cref="EntityReadDenialReason.NotFoundOrForeignTenant"/> already merges them.
    ///         This is the merge that matters: splitting it is what would let a caller probe whether
    ///         a given id exists in someone else's tenant.</item>
    /// </list>
    ///
    /// <para>
    /// So a caller CAN tell "you may not see this type" apart from "this record is gone", and CANNOT
    /// tell "gone" apart from "someone else's". That is the intended line. The first distinction is
    /// the one an operator needs — a reference rendering as a dash is a role misconfiguration or a
    /// deleted record, and those have opposite fixes — and it costs nothing, because a caller
    /// holding the target type's view permission can already enumerate every row of that type in
    /// their own tenant through <see cref="SearchAsync"/>.
    /// </para>
    /// </summary>
    Task<Result<EntityLookupItem>> ResolveAsync(string entityTypeKey, Guid entityId, CancellationToken ct);

    /// <summary>
    /// The entity types that are actually selectable for the current caller right now: registered,
    /// backed by a live provider, and permitted. Lets a UI populate a "pick an entity type" control
    /// without probing each key and collecting a fistful of Forbidden results.
    /// </summary>
    IReadOnlyList<EntityTypeItem> GetAvailableTypes();
}
