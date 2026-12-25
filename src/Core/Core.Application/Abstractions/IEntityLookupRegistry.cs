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
/// <see cref="ContactSummary"/>.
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
/// <summary>
/// Represents the EntityLookupItem type.
/// </summary>
public sealed record EntityLookupItem(
    Guid Id,
    string DisplayName,
    string? Secondary,
    bool IsActive
);

/// <summary>
/// What a provider hands back: the projection a picker will render, plus the ONE fact the registry
/// needs in order to police it — which tenant owns the row.
///
/// <para>
/// WHY THE TENANT ID TRAVELS SEPARATELY rather than being folded into
/// <see cref="EntityLookupItem"/>. It is not part of the picker's contract and must never reach the
/// wire: <c>EntityLookupItemResponse</c> is built from the <see cref="Item"/> alone, so a tenant id
/// cannot leak into a dropdown by accident. It exists purely so
/// <see cref="IEntityLookupRegistry"/> can apply <see cref="EntityLookupScope.Permits"/> centrally,
/// once, for every provider that exists now and every one added later.
/// </para>
///
/// <para>
/// AND WHY IT IS A REQUIRED POSITIONAL PARAMETER. The author of the next provider cannot compile
/// without deciding what to put here, which is the moment they have to think about tenancy. If they
/// get it wrong in the lazy direction — null, or a tenant that is not the caller's — the registry
/// drops the row and the picker looks broken. The only way to leak through this shape is to
/// deliberately fabricate the caller's own tenant id onto a foreign row, which is not something anyone
/// does by forgetting.
/// </para>
/// </summary>
/// <param name="Item">The projection the caller will see. Never null.</param>
/// <param name="TenantId">
/// The tenant that owns this row, exactly as the owning module stores it. Null means platform-owned —
/// which for a referenceable RECORD means "belongs to the platform", not "shared with everyone"; see
/// <see cref="EntityLookupScope"/> for why those two readings of null must not be conflated.
/// </param>
/// <summary>
/// Represents the EntityLookupRow type.
/// </summary>
public sealed record EntityLookupRow(EntityLookupItem Item, Guid? TenantId);

/// <summary>
/// A page request against one registered entity type.
/// </summary>
/// <param name="EntityTypeKey">A key registered in <see cref="IEntityTypeRegistry"/>, e.g. "hrms.staff-member".</param>
/// <param name="Search">Free-text filter, provider-defined which columns it matches. Null or blank means unfiltered; values over <see cref="MaxSearchLength"/> characters are rejected.</param>
/// <param name="Page">1-based. Values below 1 are normalized before the provider query.</param>
/// <param name="PageSize">Normalized to 1 through <see cref="PagedResult{T}.MaxPageSize"/> before the provider query.</param>
/// <summary>
/// Represents the EntityLookupRequest type.
/// </summary>
public sealed record EntityLookupRequest(
    string EntityTypeKey,
    string? Search,
    int Page,
    int PageSize
)
{
    /// <summary>Maximum raw search length accepted by the shared entity-lookup boundary.</summary>
    public const int MaxSearchLength = 256;
}

/// <summary>
/// Implemented by each module to make its own entity types selectable from another module's picker.
///
/// The implementing module MUST use its own persistence boundary and apply the resolved tenant and
/// row-visibility scope inside the owning query before matching, counting, ranking, paging, or
/// resolving by ID. Ordinary repositories and ambient query filters are preferred. An ambient tenant
/// filter can, however, be narrower than an authorized hierarchy scope; in that case a module-owned
/// query may bypass that narrower filter only if it reapplies the exact registry-resolved tenant list
/// and every other relevant visibility predicate, including soft-delete, in SQL. Never use
/// <c>IgnoreQueryFilters</c> without restoring those predicates. A second DbContext or unscoped raw SQL
/// must not broaden the picker beyond the resolved scope.
///
/// A provider does NOT check permissions. <see cref="IEntityLookupRegistry"/> enforces the entity
/// type's own permission resource once, centrally, before it dispatches here — so a provider cannot
/// forget to, and six pickers cannot each get it subtly different.
///
/// <para>
/// NOR DOES A PROVIDER GET THE FINAL SAY ON TENANCY. Every method receives the
/// <see cref="EntityLookupScope"/> the registry resolved from the target type's view permission, and
/// every row a provider returns is re-checked against that scope by the registry before the caller
/// sees it. Paged search also requires the owning provider to apply scope before count and pagination;
/// a row-level recheck cannot repair an over-broad count. The two halves do different jobs and both
/// are needed:
/// </para>
///
/// <list type="number">
///   <item><b>Apply scope inside the owning query.</b> Tenant and row-visibility predicates must be
///         applied before search matching, candidate ranking, count, ordering and pagination. The
///         provider must set <see cref="EnforcesScopeInSearchQuery"/> only when that is true.</item>
///   <item><b>The registry fails closed.</b> Providers that have not opted into query-level scope are
///         not queried. If a provider claims scope enforcement but returns an out-of-scope row, the
///         registry rejects the whole page so neither those rows nor a potentially over-broad count
///         reaches the caller.</item>
/// </list>
///
/// Registered per module as <c>AddScoped&lt;IEntityLookupProvider, XLookupProvider&gt;()</c>, the same
/// discovery pattern as <see cref="IEntityExistenceChecker"/>.
/// </summary>
public interface IEntityLookupProvider
{
    /// <summary>The entity-type key(s) this provider can answer for. Must be keys registered via <see cref="IEntityTypeCatalog"/>.</summary>
    IReadOnlyList<string> HandledKeys { get; }

    /// <summary>
    /// Declares that every search predicate derived from the resolved caller scope is applied by the
    /// owning query before matching, count, ranking, ordering and pagination. The secure default is
    /// false: a provider must opt in only after its repository path and tests prove this contract.
    /// This property applies to paged search; single-record resolution is independently checked by
    /// the registry and does not expose aggregate counts.
    /// </summary>
    bool EnforcesScopeInSearchQuery => false;

    /// <summary>
    /// Declares that the projection returned by <see cref="ResolveAsync"/> contains only fields the
    /// target module permits this caller to see. The secure default is false; providers that expose
    /// caller-restricted fields must remain unavailable until they enforce those restrictions.
    /// Tenant scope is still checked centrally on the returned row.
    /// </summary>
    bool EnforcesFieldVisibilityForResolution => false;

    /// <summary>
    /// One page of selectable rows. Ordering must be stable across calls — an unstable order makes
    /// page 2 of a paged picker return rows the caller already saw on page 1.
    /// </summary>
    /// <param name="request">The page request, with the entity-type key already canonicalized.</param>
    /// <param name="scope">
    /// The tenant boundary the registry resolved for this caller. Push it into the repository if the
    /// repository can take it; the registry re-applies it to every returned row either way.
    /// </param>
    /// <param name="ct">Cancellation.</param>
    Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    );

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
    ///
    /// <para>
    /// A row returned here is still checked against <paramref name="scope"/> by the registry, and a row
    /// outside it collapses into that same null-shaped answer. So an out-of-scope row — another
    /// tenant's, or a platform-owned one — is indistinguishable from a deleted one on this path too,
    /// which is exactly the property that stops this endpoint being used as an existence oracle.
    /// </para>
    /// </summary>
    Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    );

    /// <summary>
    /// Batch-resolves natural keys (codes, emails, names, titles — never raw GUIDs) in bounded &lt;= 200-key
    /// sub-batches, enforcing caller view permission, active data scope, and !IsDeleted.
    /// </summary>
    Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    ) =>
        Task.FromResult<IReadOnlyDictionary<string, EntityLookupRow>>(
            new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase)
        );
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
///   <item>the caller's EFFECTIVE SCOPE on that permission — resolved through
///         <see cref="IDataScopeService"/>, honouring per-permission overrides, active
///         <c>ScopeGrant</c>s and drill-down context — must be expressible as a row filter, or the
///         call is refused;</item>
///   <item>the provider reads through the owning module's repository, so the ambient tenant filter
///         and the soft-delete filter apply;</item>
///   <item>every row that comes back is re-checked against that scope, so a platform-owned record and
///         another tenant's record are dropped even though the ambient filter would have admitted
///         them.</item>
/// </list>
///
/// Which is exactly what the target's own list endpoint enforces, and therefore exactly as strict —
/// no looser, and no stricter in a way that would make the picker disagree with the screen it
/// mirrors. Gate 3 is the one this seam shipped without: every list handler in Identity resolves its
/// scope through <see cref="IDataScopeService"/>, so a picker that skipped it showed a narrowed admin
/// the whole tenant. Gate 5 is the one the ambient filter cannot provide, because that filter
/// deliberately admits <c>TenantId == null</c> so shared CONFIGURATION reaches every tenant — a rule
/// that is right for an option set and wrong for a person.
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
    Task<Result<PagedResult<EntityLookupItem>>> SearchAsync(
        EntityLookupRequest request,
        CancellationToken ct
    );

    /// <summary>
    /// Resolves ONE already-stored reference to the row it points at, through the identical gates
    /// <see cref="SearchAsync"/> runs: registered type, the target type's own
    /// <c>{PermissionResource}.view</c>, that permission's effective SCOPE, a live provider, the owning
    /// module's tenant- and soft-delete-filtered repository, and a final scope check on the row itself.
    /// Nothing about this being a "display-only" read relaxes any of them — a display name is data
    /// belonging to the target module, and the fact that the caller already holds the id is not a
    /// permission.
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
    ///         permission, OR holds it at a scope this seam cannot honour (<c>own</c>, or a scope that
    ///         resolves to no accessible tenant at all). Self-knowable either way: both describe the
    ///         caller's own grant, not the target's existence, and the caller learns nothing they could
    ///         not learn by reading their own permission set. The two share one code deliberately —
    ///         splitting them would say nothing a caller needs and everything an operator needs is in
    ///         the log line and the message.</item>
    ///   <item><see cref="ErrorCodes.ModuleDependencyUnavailable"/> — no provider is composed into
    ///         this host. Again a deployment fact, and one an operator has to be able to see.</item>
    ///   <item><see cref="ErrorCodes.NotFound"/> — THE MERGED ONE. Deleted, soft-deleted, belonging to
    ///         another tenant, and platform-owned-while-the-caller-is-a-tenant are one
    ///         indistinguishable answer, exactly as
    ///         <see cref="EntityReadDenialReason.NotFoundOrForeignTenant"/> already merges the first
    ///         three. This is the merge that matters: splitting it is what would let a caller probe
    ///         whether a given id exists in someone else's tenant — or in the platform's.</item>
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
    Task<Result<EntityLookupItem>> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        CancellationToken ct
    );

    Task<Result<IReadOnlyDictionary<string, EntityLookupItem>>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        CancellationToken ct = default
    );

    /// <summary>
    /// The entity types that are actually selectable for the current caller right now: registered,
    /// backed by a live provider, and permitted. Lets a UI populate a "pick an entity type" control
    /// without probing each key and collecting a fistful of Forbidden results.
    ///
    /// <para>
    /// SCOPE IS DELIBERATELY NOT CONSULTED HERE, so a caller whose <c>own</c>-scoped permission will be
    /// refused by <see cref="SearchAsync"/> still sees the type listed. Two reasons. It discloses
    /// nothing: this list is a function of the caller's own permission set and the deployment's
    /// registered types, both of which they may read directly. And it stays synchronous — resolving a
    /// scope per type means a scope-grant lookup per type on every page load, to buy a cosmetic
    /// improvement to an error the search path already reports precisely.
    /// </para>
    /// </summary>
    IReadOnlyList<EntityTypeItem> GetAvailableTypes();
}
