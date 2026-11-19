using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace Core.Application.Services;

/// <summary>
/// Enforces the target entity type's own read permission AND that permission's effective data scope,
/// then dispatches to whichever <see cref="IEntityLookupProvider"/> declares it handles the key, and
/// finally re-checks every row that comes back against the scope. Scoped — resolves the full set of
/// DI-registered providers fresh per request, same lifetime as the DbContexts they depend on.
///
/// Every early return here is a denial, not an empty page. See
/// <see cref="IEntityLookupRegistry"/> for why that asymmetry with
/// <see cref="IEntityExistenceRegistry"/> is deliberate.
/// </summary>
public sealed class EntityLookupRegistry : IEntityLookupRegistry
{
    private readonly IEnumerable<IEntityLookupProvider> _providers;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScope;
    private readonly ILogger<EntityLookupRegistry> _logger;

    public EntityLookupRegistry(
        IEnumerable<IEntityLookupProvider> providers,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        IDataScopeService dataScope,
        ILogger<EntityLookupRegistry> logger
    )
    {
        _providers = providers;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _dataScope = dataScope;
        _logger = logger;
    }

    public async Task<Result<PagedResult<EntityLookupItem>>> SearchAsync(
        EntityLookupRequest request,
        CancellationToken ct
    )
    {
        // Normalize paging before it reaches a module provider. PagedResult clamps response metadata,
        // but doing that after the query is too late: providers commonly calculate Skip offsets from
        // these values, and a negative or overflowing offset can fail in the database layer.
        var normalizedPage = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, PagedResult<EntityLookupItem>.MaxPageSize);
        if ((long)(normalizedPage - 1) * pageSize > int.MaxValue)
        {
            return Result.Failure<PagedResult<EntityLookupItem>>(
                Error.Validation(ErrorCodes.ValidationFailed, "The requested page is too large.")
            );
        }

        request = request with { Page = normalizedPage, PageSize = pageSize };

        if (request.Search is { Length: > EntityLookupRequest.MaxSearchLength })
        {
            return Result.Failure<PagedResult<EntityLookupItem>>(
                Error.Validation(
                    ErrorCodes.ValidationFailed,
                    $"Search text cannot exceed {EntityLookupRequest.MaxSearchLength} characters."
                )
            );
        }

        // Registered, permitted, provider-backed, in-scope -- the identical four gates ResolveAsync
        // runs, shared through ResolveGatesAsync rather than duplicated, so the paged path and the
        // single-row path cannot end up enforcing different things. The one behavioural change from the
        // hand-inlined version this replaced: an unregistered key now reports
        // ErrorCodes.UnknownEntityType rather than the generic ErrorCodes.NotFound, so a caller can
        // tell "no such entity type in this deployment" from "no such row", which is precisely the
        // distinction ResolveAsync's contract turns on.
        var (entityType, provider, scope, failure) = await ResolveGatesAsync(
            request.EntityTypeKey,
            ct
        );
        if (failure is not null)
        {
            return Result.Failure<PagedResult<EntityLookupItem>>(failure);
        }

        if (!provider!.EnforcesScopeInSearchQuery)
        {
            _logger.LogError(
                "Entity lookup provider for {EntityTypeKey} has not opted into query-level scope enforcement.",
                entityType!.Key
            );

            return Result.Failure<PagedResult<EntityLookupItem>>(
                Error.Problem(
                    ErrorCodes.LookupScopeUnavailable,
                    "This lookup is temporarily unavailable."
                )
            );
        }

        // Tenant scoping and soft-delete filtering are ALSO applied inside the provider, by the owning
        // module's own repository, which is the only place that can get the module's own filters right.
        // The explicit provider opt-in above prevents a page or aggregate count from being queried
        // before that authorization predicate is applied.
        var page = await provider.SearchAsync(
            request with
            {
                EntityTypeKey = entityType!.Key,
            },
            scope!,
            ct
        );

        return ApplyScopeToPage(page, scope!, entityType.Key, ScopePermissionFor(entityType));
    }

    /// <summary>
    /// The single-row companion to <see cref="SearchAsync"/>, and deliberately built by REUSING its
    /// gates verbatim through <see cref="ResolveGatesAsync"/> rather than by re-listing them here. Two
    /// hand-written copies of an authorization sequence is exactly how a "display-only" path ends up
    /// one check short of the path it mirrors -- and the check it would be short of is whichever one
    /// still returns plausible-looking data when it is missing, which is true of both the permission
    /// check and the scope check.
    ///
    /// <para>
    /// The provider's own repository applies the tenant and soft-delete filters, and this method then
    /// applies the caller's resolved scope to the row that came back. A null from the provider and a
    /// row the scope rejects are reported as the SAME <see cref="ErrorCodes.NotFound"/> -- see
    /// <see cref="IEntityLookupRegistry.ResolveAsync"/> for why that merge is the one that has to hold
    /// while the other reasons stay distinguishable. If an out-of-scope row produced any other code,
    /// this endpoint would answer "does id X exist in a tenant you cannot see?" for anyone holding the
    /// target type's view permission.
    /// </para>
    /// </summary>
    public async Task<Result<EntityLookupItem>> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        CancellationToken ct
    )
    {
        if (entityId == Guid.Empty)
        {
            return Result.Failure<EntityLookupItem>(
                Error.Validation(ErrorCodes.Required, "A record id is required.")
            );
        }

        var (entityType, provider, scope, failure) = await ResolveGatesAsync(entityTypeKey, ct);
        if (failure is not null)
        {
            return Result.Failure<EntityLookupItem>(failure);
        }

        if (!provider!.EnforcesFieldVisibilityForResolution)
        {
            _logger.LogError(
                "Entity lookup provider for {EntityTypeKey} has not opted into field-safe resolution.",
                entityType!.Key
            );

            return Result.Failure<EntityLookupItem>(
                Error.Problem(
                    ErrorCodes.LookupScopeUnavailable,
                    "This lookup is temporarily unavailable."
                )
            );
        }

        var row = await provider.ResolveAsync(entityType!.Key, entityId, scope!, ct);

        if (row is not null && !scope!.Permits(row.TenantId))
        {
            // Logged as a warning because this is the interesting case: the row EXISTS and the owning
            // module's own filters let it through, and it is the caller's permission SCOPE that
            // excludes it. On the three providers shipped today that means a platform-owned person row
            // being asked for by a tenant admin -- either a real reference to a record that tenant
            // should never have been able to pick, or a provider that failed to report its tenant.
            _logger.LogWarning(
                "Entity lookup resolve for {EntityTypeKey} dropped a row outside the caller's scope "
                    + "for permission {Permission}.",
                entityType.Key,
                ScopePermissionFor(entityType)
            );

            row = null;
        }

        // Deleted, soft-deleted, another tenant's row, and a platform-owned row are ONE answer here,
        // on purpose. The provider read through its own tenant-filtered repository, so it cannot tell
        // the first three apart either -- and if the fourth were distinguishable, a caller could test
        // whether a given id belongs to the platform rather than to them.
        return row is null
            ? Result.Failure<EntityLookupItem>(
                Error.NotFound(
                    ErrorCodes.NotFound,
                    $"No '{entityType.Key}' record was found for this reference."
                )
            )
            : Result.Success(row.Item);
    }

    public async Task<
        Result<IReadOnlyDictionary<string, EntityLookupItem>>
    > ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        CancellationToken ct = default
    )
    {
        var (entityType, provider, scope, failure) = await ResolveGatesAsync(entityTypeKey, ct);
        if (failure is not null)
        {
            return Result.Failure<IReadOnlyDictionary<string, EntityLookupItem>>(failure);
        }

        if (!provider!.EnforcesScopeInSearchQuery || !provider.EnforcesFieldVisibilityForResolution)
        {
            return Result.Failure<IReadOnlyDictionary<string, EntityLookupItem>>(
                Error.Problem(
                    ErrorCodes.LookupScopeUnavailable,
                    "This lookup is temporarily unavailable for batch resolution."
                )
            );
        }

        var sanitizedKeys = new List<string>();
        foreach (var rawKey in naturalKeys)
        {
            var normalized = rawKey?.Trim();
            if (string.IsNullOrEmpty(normalized))
                continue;

            // Block raw internal GUID probing as a natural lookup key
            if (SpreadsheetValueNormalizer.LooksLikeRawGuid(normalized))
            {
                return Result.Failure<IReadOnlyDictionary<string, EntityLookupItem>>(
                    Error.Validation(
                        ErrorCodes.ValidationFailed,
                        $"Lookup key '{normalized}' for '{entityType!.Key}' cannot be a raw internal GUID; supply a natural code, email, or name."
                    )
                );
            }

            sanitizedKeys.Add(normalized);
        }

        var distinctKeys = sanitizedKeys.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var resolved = new Dictionary<string, EntityLookupItem>(StringComparer.OrdinalIgnoreCase);

        // Partition IN (...) queries into <= 200-key batches (safe for Oracle 1,000 IN limit & SQL Server 2,100 params)
        foreach (var chunk in distinctKeys.Chunk(200))
        {
            ct.ThrowIfCancellationRequested();
            var batchResult = await provider.ResolveByNaturalKeysBatchAsync(
                entityType!.Key,
                chunk,
                scope!,
                ct
            );

            foreach (var (key, row) in batchResult)
            {
                if (scope!.Permits(row.TenantId))
                {
                    resolved[key] = row.Item;
                }
            }
        }

        return Result.Success<IReadOnlyDictionary<string, EntityLookupItem>>(resolved);
    }

    /// <summary>
    /// Rechecks the provider's query-level scope claim for each returned row. A contradiction fails
    /// the whole page so a buggy provider cannot leak either a row or its untrusted total count.
    ///
    /// <para>
    /// The owning module must compute the count with the same authorized query predicates as the page.
    /// If the registry detects any returned row outside that scope, it cannot repair the provider's
    /// count or page boundaries, so it refuses the entire result instead of returning an inaccurate
    /// count or a short page.
    /// </para>
    /// </summary>
    private Result<PagedResult<EntityLookupItem>> ApplyScopeToPage(
        PagedResult<EntityLookupRow> page,
        EntityLookupScope scope,
        string entityTypeKey,
        string permission
    )
    {
        var permitted = new List<EntityLookupItem>(page.Items.Count);
        var dropped = 0;

        foreach (var row in page.Items)
        {
            if (scope.Permits(row.TenantId))
            {
                permitted.Add(row.Item);
            }
            else
            {
                dropped++;
            }
        }

        if (dropped > 0)
        {
            _logger.LogError(
                "Entity lookup provider for {EntityTypeKey} returned {DroppedCount} rows outside "
                    + "the resolved scope for permission {Permission}; the page was rejected.",
                entityTypeKey,
                dropped,
                permission
            );

            return Result.Failure<PagedResult<EntityLookupItem>>(
                Error.Problem(
                    ErrorCodes.LookupScopeUnavailable,
                    "This lookup is temporarily unavailable."
                )
            );
        }

        return Result.Success(
            new PagedResult<EntityLookupItem>(
                permitted,
                page.TotalCount,
                page.PageNumber,
                page.PageSize,
                page.MayHaveMoreResults
            )
        );
    }

    /// <summary>
    /// The registered / permitted / provider-backed / in-scope sequence, in that order, shared by
    /// <see cref="SearchAsync"/> and <see cref="ResolveAsync"/> so the two cannot drift apart. Returns
    /// the resolved entity type, provider and scope on success, or the <see cref="Error"/> that denied
    /// it. Ordered cheapest-first, so a caller without the permission never causes the provider set to
    /// be scanned, let alone a scope-grant lookup or a database read.
    /// </summary>
    private async Task<(
        EntityTypeItem? EntityType,
        IEntityLookupProvider? Provider,
        EntityLookupScope? Scope,
        Error? Failure
    )> ResolveGatesAsync(string entityTypeKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(entityTypeKey))
        {
            return (
                null,
                null,
                null,
                Error.Validation(ErrorCodes.Required, "An entity type key is required.")
            );
        }

        // 1. Registered? An unregistered key has no known permission resource, so there is no
        //    permission to check and nothing safe to fall back to.
        var entityType = _entityTypes.Get(entityTypeKey);
        if (entityType is null)
        {
            return (
                null,
                null,
                null,
                Error.NotFound(
                    ErrorCodes.UnknownEntityType,
                    $"Entity type '{entityTypeKey}' is not registered."
                )
            );
        }

        // 2. Permitted? This is the whole point of routing a picker through here: the caller is held
        //    to the TARGET's permission, not to the calling module's. Someone who may administer
        //    custom fields does not thereby get to enumerate staff -- nor to read one staff member's
        //    name through a reference they happen to hold.
        var permission = ScopePermissionFor(entityType);
        if (!_currentUser.HasPermission(permission))
        {
            // Logged, because a picker being denied is far more likely a mis-provisioned role than
            // an attack, and the admin's report will be "the dropdown is empty".
            _logger.LogInformation(
                "Entity lookup denied for {EntityTypeKey}: caller lacks {Permission}.",
                entityType.Key,
                permission
            );

            return (
                entityType,
                null,
                null,
                Error.Forbidden(ErrorCodes.Forbidden, $"Permission '{permission}' is required.")
            );
        }

        // 3. Backed by a live provider? In split-deployment mode the owning module may not be
        //    composed into this host at all. That is a dependency failure, not "no results" --
        //    reporting an empty page here would tell the admin their staff list is empty.
        //
        //    Checked BEFORE the scope, and the order is a cost decision, not a security one: resolving
        //    a scope can hit the ScopeGrant table and the tenant hierarchy, and there is no reason to
        //    pay for that when the module that owns the data is not even in this host. Nothing about
        //    the scope check depends on the provider, so the two are freely orderable.
        var provider = Resolve(entityType.Key);
        if (provider is null)
        {
            _logger.LogWarning(
                "Entity type {EntityTypeKey} is registered but no IEntityLookupProvider handles it. "
                    + "The owning module ({OwningModule}) is either not composed into this host or has not "
                    + "registered a provider.",
                entityType.Key,
                entityType.OwningModule
            );

            return (
                entityType,
                null,
                null,
                Error.Problem(
                    ErrorCodes.ModuleDependencyUnavailable,
                    $"Lookup for '{entityType.Key}' is unavailable because the owning module "
                        + $"({entityType.OwningModule}) is not available."
                )
            );
        }

        // 4. In scope? Holding {resource}.view is not the same as holding it over every row of that
        //    resource, and this is the gate the seam shipped without. Every list handler in Identity
        //    resolves its scope through IDataScopeService before it queries; the picker did not, so an
        //    admin narrowed to own_tenant saw their narrowed list on the screen and the ambient set --
        //    which includes platform-owned rows -- through the dropdown.
        var (scope, scopeFailure) = await ResolveScopeAsync(entityType, permission, ct);
        if (scopeFailure is not null)
        {
            return (entityType, provider, null, scopeFailure);
        }

        return (entityType, provider, scope, null);
    }

    /// <summary>
    /// Turns the caller's effective <see cref="DataScope"/> on the target type's view permission into
    /// the row filter this seam can actually enforce -- or refuses.
    ///
    /// <para>HOW EACH SCOPE MAPS, and where the constraint lands:</para>
    ///
    /// <list type="bullet">
    ///   <item><b><see cref="DataScope.Own"/> — REFUSED.</b> "Own" means <c>CreatedBy ==
    ///         CurrentUserId</c>. Nothing on this seam can express that: no lookup provider's
    ///         repository accepts a creator predicate, <see cref="EntityLookupRow"/> carries no
    ///         creator, and for the record types a picker points AT — a person, an admin, a team — "the
    ///         ones I created" is not even a coherent product question. The tempting fallback is to
    ///         treat it as <see cref="DataScope.OwnTenant"/>, which would hand the caller the entire
    ///         tenant: strictly WIDER than the scope they were granted, and precisely the widening this
    ///         fix exists to remove. So it fails closed. An admin who genuinely needs to pick records
    ///         needs a tenant-level scope on that permission, and refusing says so plainly instead of
    ///         quietly over-serving.</item>
    ///   <item><b><see cref="DataScope.OwnTenant"/></b> — the one tenant
    ///         <see cref="IDataScopeService.GetAccessibleTenantIdsAsync"/> reports, platform rows
    ///         excluded. Expressible as a predicate, so it is applied rather than refused.</item>
    ///   <item><b><see cref="DataScope.Hierarchy"/></b> — that tenant plus its descendants, platform
    ///         rows excluded. Note the ambient EF filter caps the caller at their own tenant regardless
    ///         (it compares against a single <c>CurrentTenantId</c>), so in practice a hierarchy caller
    ///         sees their own tenant here even though the predicate would allow children. That makes
    ///         the picker NARROWER than the hierarchy list screen, never wider — a usability gap owned
    ///         by the ambient filter, not a leak, and not one this seam may fix by widening.</item>
    ///   <item><b><see cref="DataScope.ContextTenant"/></b> — drill-down, which
    ///         <see cref="IDataScopeService"/> gives top priority and <c>CurrentUserService</c> gates
    ///         behind <c>tenants.drill_down</c>. The drilled-into tenant and its descendants, platform
    ///         rows EXCLUDED: an operator inside a tenant's context is looking at that tenant's
    ///         records, and a platform-owned person is not one of them. Drill-down keeps working
    ///         exactly as before for tenant-owned rows.</item>
    ///   <item><b><see cref="DataScope.AllTenants"/></b> — splits on who holds it.
    ///         <see cref="IDataScopeService.GetAccessibleTenantIdsAsync"/> returns null only for a
    ///         principal with no home tenant, i.e. a platform admin: unrestricted, and platform rows
    ///         VISIBLE, which is the half of the ruling that says platform records belong to platform
    ///         admins. A tenant admin carrying an <c>all_tenants</c> override is capped by that same
    ///         method to their own hierarchy and gets a tenant list, so platform rows stay hidden from
    ///         them — a tenant admin can never see upward, whatever their override says.</item>
    ///   <item><b>Anything that resolves to NO accessible tenant — REFUSED.</b> Reachable today via a
    ///         permission-scope override or an ad-hoc grant that names a scope this deployment cannot
    ///         satisfy. The alternative is an empty picker, and an empty picker is a false statement
    ///         ("there are no staff members") rendered as a normal result. <c>EntityLookupScope</c>
    ///         makes the zero-tenant state unrepresentable so this branch cannot be skipped by
    ///         accident.</item>
    /// </list>
    /// </summary>
    private async Task<(EntityLookupScope? Scope, Error? Failure)> ResolveScopeAsync(
        EntityTypeItem entityType,
        string permission,
        CancellationToken ct
    )
    {
        // TWO CALLS, AND THE COST IS DELIBERATE. GetAccessibleTenantIdsAsync resolves the effective
        // scope again internally, so asking for the scope name first means the permission row and any
        // active ScopeGrant are looked up twice per lookup call. The alternative is to skip this call
        // and infer the refusals from an empty tenant list -- which works today only because
        // GetAccessibleTenantIdsAsync happens to have no `Own` case, and would silently start honouring
        // a scope this seam cannot express the day someone adds one. Two extra reads on a picker call
        // is a much better trade than a permission-widening that nothing would report.
        var effectiveScope = await _dataScope.GetEffectiveScopeAsync(permission, ct);

        // Checked explicitly rather than relying on GetAccessibleTenantIdsAsync collapsing "own" into
        // an empty list through its default arm. That collapse is real today and would produce the same
        // refusal, but it is incidental: the day someone adds an `Own` case to that switch, this seam
        // would start honouring a scope it cannot express. An explicit refusal here does not depend on
        // a switch statement in another class continuing to have a hole in it.
        if (string.Equals(effectiveScope, DataScope.Own, StringComparison.Ordinal))
        {
            _logger.LogInformation(
                "Entity lookup denied for {EntityTypeKey}: {Permission} is scoped to '{Scope}', which "
                    + "a record lookup cannot express.",
                entityType.Key,
                permission,
                effectiveScope
            );

            return (
                null,
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    $"Permission '{permission}' is granted at '{DataScope.Own}' scope, which cannot be "
                        + $"applied to a record lookup. A tenant-level scope is required to browse "
                        + $"'{entityType.Key}' records."
                )
            );
        }

        var accessibleTenantIds = await _dataScope.GetAccessibleTenantIdsAsync(permission, ct);

        // null means "no tenant restriction", which GetAccessibleTenantIdsAsync produces only for
        // all_tenants held by a principal with no home tenant. That is the platform admin, and the only
        // principal who may see platform-owned rows.
        if (accessibleTenantIds is null)
        {
            return (EntityLookupScope.PlatformWide, null);
        }

        if (accessibleTenantIds.Count == 0)
        {
            _logger.LogInformation(
                "Entity lookup denied for {EntityTypeKey}: {Permission} resolves to '{Scope}' with no "
                    + "accessible tenant.",
                entityType.Key,
                permission,
                effectiveScope
            );

            return (
                null,
                Error.Forbidden(
                    ErrorCodes.Forbidden,
                    $"Permission '{permission}' resolves to no accessible tenant, so no "
                        + $"'{entityType.Key}' records can be browsed."
                )
            );
        }

        return (EntityLookupScope.ForTenants(accessibleTenantIds), null);
    }

    public IReadOnlyList<EntityTypeItem> GetAvailableTypes()
    {
        return _entityTypes
            .GetAll()
            .Where(t => Resolve(t.Key) is not null)
            .Where(t => _currentUser.HasPermission(ScopePermissionFor(t)))
            .ToList();
    }

    /// <summary>
    /// The one place the permission code is built, so the permission that is CHECKED and the permission
    /// whose SCOPE is resolved are the same string by construction. Two independent
    /// <c>$"{resource}.view"</c> expressions would work today and diverge the first time a resource
    /// needed a different verb.
    /// </summary>
    private static string ScopePermissionFor(EntityTypeItem entityType) =>
        $"{entityType.PermissionResource}.view";

    private IEntityLookupProvider? Resolve(string entityTypeKey) =>
        _providers.FirstOrDefault(p =>
            p.HandledKeys.Contains(entityTypeKey, StringComparer.OrdinalIgnoreCase)
        );
}
