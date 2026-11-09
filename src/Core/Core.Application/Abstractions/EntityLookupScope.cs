namespace Core.Application.Abstractions;

/// <summary>
/// The tenant boundary a single entity-lookup call is allowed to see, resolved ONCE by
/// <see cref="IEntityLookupRegistry"/> from the target type's own <c>{PermissionResource}.view</c>
/// scope and then carried through the whole call.
///
/// <para>
/// WHY THIS TYPE EXISTS AT ALL. The lookup seam used to authorize with a bare
/// <c>HasPermission("{resource}.view")</c> and then lean entirely on the ambient EF tenant filter.
/// That is two separate mistakes. First, it discards <see cref="IDataScopeService"/> — an admin whose
/// <c>{resource}.view</c> is narrowed to <c>own_tenant</c> or <c>own</c> saw the narrowed set on every
/// list screen (which all resolve their scope) and the unnarrowed set through the picker, because the
/// picker never asked. Second, the ambient filter is <c>TenantId == null || TenantId ==
/// CurrentTenantId</c> — deliberately, so that shared CONFIGURATION reaches every tenant — which means
/// platform-owned RECORDS were admitted to every tenant's picker too. <c>StaffMember.TenantId</c> and
/// <c>PartyPerson.TenantId</c> are both nullable, so those rows exist.
/// </para>
///
/// <para>
/// THE null-TenantId DISTINCTION THAT MATTERS. <c>TenantId == null</c> means two different things in
/// this product and they must not be conflated. On configuration — a <c>CustomField</c>, an
/// <c>OptionSet</c> — it means "platform-owned, inherited by every tenant", and every tenant MUST keep
/// reading it. On a referenceable RECORD — a person, an admin, a team, a branch — it means
/// "platform-owned", and a tenant must not see it. This type expresses the RECORD reading only, which
/// is why it lives on the lookup seam and not in the ambient filter: putting it in the filter would
/// strip every tenant of its shared configuration, which is a worse outcome than the leak it fixes.
/// </para>
///
/// <para>
/// This is the authorized tenant boundary, not merely a narrowing hint. Providers must apply a
/// non-null <see cref="TenantIds"/> list inside the owning-module query before matching, count, ranking,
/// or paging. An ambient DbContext filter may be narrower than an authorized hierarchy list; a provider
/// may bypass that narrower tenant filter only when it reapplies the exact registry-resolved tenant list
/// and every other relevant visibility predicate (including soft-delete) in SQL. Never call
/// <c>IgnoreQueryFilters</c> without restoring those predicates. The registry rechecks returned rows via
/// <see cref="Permits"/> as defense in depth. A null list is the platform-wide scope, not permission to
/// enumerate all tenant-owned rows: platform-owned records remain bounded by the ambient platform
/// context unless the authorization layer supplies an explicit tenant list.
/// </para>
/// </summary>
public sealed class EntityLookupScope
{
    private EntityLookupScope(IReadOnlyList<Guid>? tenantIds)
    {
        TenantIds = tenantIds;
    }

    /// <summary>
    /// The exact tenants whose rows this caller may see, or null for platform-wide scope.
    ///
    /// <para>
    /// Passed down to providers so a provider whose repository accepts a tenant list can push the
    /// authorized constraint into SQL and get an exact page and an exact total count. This list may
    /// include authorized hierarchy tenants beyond the ambient home tenant. Providers whose repository
    /// takes no such parameter cannot enforce it in SQL and are constrained by the registry instead —
    /// see <see cref="IEntityLookupProvider"/>.
    /// </para>
    /// </summary>
    public IReadOnlyList<Guid>? TenantIds { get; }

    /// <summary>
    /// Whether rows with <c>TenantId == null</c> — platform-owned records — are visible.
    ///
    /// <para>
    /// DERIVED, not stored, and that is the point. "Unrestricted by tenant id" and "is a platform
    /// principal" are the same fact: <see cref="IDataScopeService.GetAccessibleTenantIdsAsync"/>
    /// returns null only for <c>all_tenants</c> held by a principal with no home tenant
    /// (<c>ClaimTenantId == null</c>) — a tenant admin who somehow carries an <c>all_tenants</c>
    /// override is capped to their own hierarchy and gets a list, not null. Deriving the two from one
    /// field makes it impossible for them to disagree; storing them separately would let a future
    /// construction site set "no tenant restriction" and "platform rows allowed" independently, and the
    /// combination that leaks is the easy one to write by accident.
    /// </para>
    /// </summary>
    public bool AllowsPlatformRows => TenantIds is null;

    /// <summary>
    /// A platform principal: no home tenant, <c>all_tenants</c> scope. Sees platform-owned rows, and is
    /// not restricted to any tenant list — though in practice the ambient filter still caps them at
    /// <c>TenantId == null</c> until they drill down, because <c>CurrentTenantId</c> is null for them.
    /// </summary>
    public static EntityLookupScope PlatformWide { get; } = new(null);

    /// <summary>
    /// A tenant-bounded caller: only rows belonging to one of <paramref name="tenantIds"/>, and never a
    /// platform-owned row.
    ///
    /// <para>
    /// THROWS on an empty list rather than producing a scope that permits nothing. A deny-everything
    /// scope would flow through the seam and surface as an empty picker, and an empty picker is a false
    /// statement — "there are no staff members" — rendered as a normal result. The registry therefore
    /// has to REFUSE a caller whose scope resolves to no tenants at all, and making that state
    /// unrepresentable here is what forces it to.
    /// </para>
    /// </summary>
    public static EntityLookupScope ForTenants(IReadOnlyList<Guid> tenantIds)
    {
        ArgumentNullException.ThrowIfNull(tenantIds);

        if (tenantIds.Count == 0)
        {
            throw new ArgumentException(
                "An entity-lookup scope cannot be bounded to zero tenants. A caller whose effective "
                    + "scope grants no tenant must be refused by the registry, not handed an empty page.",
                nameof(tenantIds)
            );
        }

        return new EntityLookupScope(tenantIds);
    }

    /// <summary>
    /// Whether one row, identified only by the tenant that owns it, is inside this scope.
    ///
    /// <para>
    /// A null <paramref name="rowTenantId"/> is a platform-owned record and is admitted only to a
    /// platform principal. Everything else must name a tenant this scope lists. Note that a provider
    /// which reports null for rows it simply did not bother to tag therefore has all of them REJECTED
    /// for every tenant caller — the failure mode of forgetting is a visibly empty picker, not a quiet
    /// cross-tenant leak. That asymmetry is deliberate and is what makes the next provider correct by
    /// default.
    /// </para>
    /// </summary>
    public bool Permits(Guid? rowTenantId) =>
        rowTenantId is null
            ? AllowsPlatformRows
            : TenantIds is null || TenantIds.Contains(rowTenantId.Value);
}
