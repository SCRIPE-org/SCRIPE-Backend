using Core.Application.Abstractions;

namespace TestCommon.Authorization;

/// <summary>
/// The single configurable <see cref="ICurrentUser"/> for tests. It replaces the thirteen
/// private <c>TestCurrentUser</c> copies that used to live one-per-file across
/// <c>tests/API.IntegrationTests</c>, every one of which hardcoded
/// <c>HasPermission(...)</c> to return true.
///
/// <para>
/// <b>It denies by default, and that is the whole point.</b> A freshly built instance holds
/// no permissions, no roles, no scope overrides and no tenant. Every grant is explicit and
/// additive. The copies this replaces answered <c>true</c> to every authorization question
/// ever asked of them, which meant no integration test in any module could fail on
/// authorization: a handler that deleted its permission check outright would keep every one
/// of its tests green. Permissive-by-default is precisely how that happened, so this type
/// makes the opposite choice and forces each test to name the authority it actually needs.
/// </para>
///
/// <para>
/// <b>The semantics mirror <c>CurrentUserService</c> deliberately</b>, because a fake that is
/// merely restrictive is no better evidence than one that is merely permissive -- it has to be
/// wrong in the same places production is. Four behaviours are copied rather than simplified:
/// </para>
/// <list type="bullet">
///   <item><description>
///     <b>Super User does not imply permissions.</b> In production <c>HasPermission</c> is a
///     plain lookup in the cached permission set; being a Super User adds nothing to it. A
///     fake that short-circuited <c>HasPermission</c> for Super Users would hide every
///     handler that checks a permission a Super User genuinely lacks.
///   </description></item>
///   <item><description>
///     <b>Super User is role-derived</b> (<c>SUPER_USER</c> or <c>SYSTEM_SUPER_USER</c>),
///     not an independent flag, so role-based and Super-User-based gates cannot disagree.
///   </description></item>
///   <item><description>
///     <b>The tenant context override is itself permission-gated</b> behind
///     <c>tenants.drill_down</c>. Setting a context tenant without that permission does
///     nothing, exactly as in production.
///   </description></item>
///   <item><description>
///     <b>Only the system protected user reaches system-level (null-tenant) resources</b>,
///     and only a caller with a hierarchy path can widen scope to child tenants.
///   </description></item>
/// </list>
///
/// <para>
/// Build one through a static entry point and chain the grants:
/// <code>
/// FakeCurrentUser.Authenticated().ForTenant(tenantId).WithPermissions("staff-members.view")
/// FakeCurrentUser.SuperUser().ForTenant(tenantId)
/// FakeCurrentUser.Authenticated().WithScope("products.view", "all_tenants")
/// FakeCurrentUser.Authenticated().WithRestrictedFields("users", "salary")
/// </code>
/// </para>
/// </summary>
public sealed class FakeCurrentUser : ICurrentUser
{
    /// <summary>Role code that production reads as conferring Super User.</summary>
    public const string SuperUserRole = "SUPER_USER";

    /// <summary>The system-wide Super User role code.</summary>
    public const string SystemSuperUserRole = "SYSTEM_SUPER_USER";

    /// <summary>
    /// The permission that gates the <c>X-Tenant-Context</c> drill-down in production.
    /// </summary>
    public const string DrillDownPermission = "tenants.drill_down";

    private readonly HashSet<string> _permissions = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _roles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<string>> _restrictedFields = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly Dictionary<string, string> _permissionScopes = new(
        StringComparer.OrdinalIgnoreCase
    );
    private readonly Dictionary<string, string> _claims = new(StringComparer.OrdinalIgnoreCase);

    private Guid? _contextTenantId;
    private bool _includeChildTenantsRequested;

    private FakeCurrentUser() { }

    // -- Entry points ------------------------------------------------------------

    /// <summary>
    /// An authenticated user holding <b>nothing</b>: no permission, no role, no tenant, no
    /// scope override. The default starting point -- add exactly the authority under test.
    /// </summary>
    public static FakeCurrentUser Authenticated() => new();

    /// <summary>
    /// An unauthenticated caller. <see cref="Id"/> is null, which (mirroring production)
    /// makes every permission, role, restricted-field and scope lookup come back empty
    /// regardless of what was granted.
    /// </summary>
    public static FakeCurrentUser Anonymous()
    {
        var user = new FakeCurrentUser { IsAuthenticated = false, IsOperationalUser = false };
        user.Id = null;
        return user;
    }

    /// <summary>
    /// A Super User -- that is, an authenticated user carrying the <c>SUPER_USER</c> role.
    /// Note it still holds <b>no permissions</b>, matching production, where
    /// <c>HasPermission</c> consults only the permission set.
    /// </summary>
    public static FakeCurrentUser SuperUser() => Authenticated().WithRoles(SuperUserRole);

    /// <summary>
    /// The one system protected user, who bypasses permissions, tenant isolation and
    /// field-level security. Use sparingly: it is the least discriminating caller there is,
    /// so a test written around it proves the least.
    /// </summary>
    public static FakeCurrentUser SystemProtectedUser()
    {
        var user = Authenticated().WithRoles(SystemSuperUserRole);
        user.IsSystemProtectedUser = true;
        return user;
    }

    // -- Fluent grants -----------------------------------------------------------

    /// <summary>Scopes the caller to <paramref name="tenantId"/> as its home (JWT claim) tenant.</summary>
    public FakeCurrentUser ForTenant(Guid? tenantId)
    {
        ClaimTenantId = tenantId;
        return this;
    }

    /// <summary>Grants permission codes, e.g. <c>"staff-members.view"</c>. Additive.</summary>
    public FakeCurrentUser WithPermissions(params string[] permissions)
    {
        foreach (var permission in permissions)
        {
            _permissions.Add(permission);
        }

        return this;
    }

    /// <summary>Grants role codes. Additive. Adding a Super User role flips <see cref="IsSuperUser"/>.</summary>
    public FakeCurrentUser WithRoles(params string[] roles)
    {
        foreach (var role in roles)
        {
            _roles.Add(role);
        }

        return this;
    }

    /// <summary>
    /// Sets a permission-scope override, e.g. <c>WithScope("products.view", "all_tenants")</c>.
    /// </summary>
    public FakeCurrentUser WithScope(string permission, string scope)
    {
        _permissionScopes[permission] = scope;
        return this;
    }

    /// <summary>
    /// Marks <paramref name="fields"/> as field-level-security restricted on
    /// <paramref name="resource"/>, e.g. <c>WithRestrictedFields("users", "salary")</c>. Additive.
    /// </summary>
    public FakeCurrentUser WithRestrictedFields(string resource, params string[] fields)
    {
        if (!_restrictedFields.TryGetValue(resource, out var existing))
        {
            existing = [];
            _restrictedFields[resource] = existing;
        }

        foreach (var field in fields)
        {
            if (!existing.Contains(field, StringComparer.OrdinalIgnoreCase))
            {
                existing.Add(field);
            }
        }

        return this;
    }

    /// <summary>
    /// Sets the drill-down tenant context. Mirroring production, this only takes effect when
    /// the caller also holds <see cref="DrillDownPermission"/> -- without it,
    /// <see cref="ContextTenantId"/> stays null and the override is silently inert.
    /// </summary>
    public FakeCurrentUser WithTenantContext(Guid? contextTenantId)
    {
        _contextTenantId = contextTenantId;
        return this;
    }

    /// <summary>Sets the tenant hierarchy path, e.g. <c>"/root-id/child-id/"</c>.</summary>
    public FakeCurrentUser WithHierarchyPath(string? path)
    {
        TenantHierarchyPath = path;
        return this;
    }

    /// <summary>
    /// Requests hierarchy scope (the <c>X-Tenant-Scope: Hierarchy</c> header). Mirroring
    /// production, it only takes effect when a hierarchy path is also present.
    /// </summary>
    public FakeCurrentUser IncludingChildTenants()
    {
        _includeChildTenantsRequested = true;
        return this;
    }

    /// <summary>Overrides the caller's user id. Setting it to null blanks all authorization data.</summary>
    public FakeCurrentUser WithId(Guid? id)
    {
        Id = id;
        return this;
    }

    /// <summary>Overrides the display username.</summary>
    public FakeCurrentUser WithUsername(string? username)
    {
        Username = username;
        return this;
    }

    /// <summary>Sets an arbitrary claim readable through <see cref="GetClaim"/>.</summary>
    public FakeCurrentUser WithClaim(string claimType, string value)
    {
        _claims[claimType] = value;
        return this;
    }

    /// <summary>Sets the request origin details used for auditing.</summary>
    public FakeCurrentUser WithRequestOrigin(string? ipAddress, string? userAgent = null)
    {
        IpAddress = ipAddress;
        UserAgent = userAgent;
        return this;
    }

    /// <summary>Marks the caller as a non-user (client) user rather than a user.</summary>
    public FakeCurrentUser AsClientUser()
    {
        IsOperationalUser = false;
        return this;
    }

    // -- ICurrentUser ------------------------------------------------------------

    /// <inheritdoc />
    public Guid? Id { get; private set; } = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /// <inheritdoc />
    public string? Username { get; private set; } = "fake-current-user";

    /// <inheritdoc />
    public bool IsAuthenticated { get; private set; } = true;

    /// <inheritdoc />
    public bool IsOperationalUser { get; private set; } = true;

    /// <inheritdoc />
    public bool IsSystemProtectedUser { get; private set; }

    /// <summary>
    /// Role-derived, exactly as in production -- never an independent flag.
    /// </summary>
    public bool IsSuperUser => HasRole(SuperUserRole) || HasRole(SystemSuperUserRole);

    /// <inheritdoc />
    public Guid? ClaimTenantId { get; private set; }

    /// <summary>
    /// The drill-down context tenant when set and permitted, otherwise the home tenant.
    /// </summary>
    public Guid? TenantId => ContextTenantId ?? ClaimTenantId;

    /// <inheritdoc />
    public string? TenantHierarchyPath { get; private set; }

    /// <summary>
    /// True only when hierarchy scope was requested <b>and</b> a hierarchy path exists --
    /// production refuses to widen scope for a caller who was never granted one.
    /// </summary>
    public bool IncludeChildTenants =>
        _includeChildTenantsRequested && !string.IsNullOrEmpty(TenantHierarchyPath);

    /// <summary>
    /// Null unless the caller holds <see cref="DrillDownPermission"/>. That permission is the
    /// guard on tenant-context switching in production, so an unprivileged caller cannot
    /// widen its own scope by asking.
    /// </summary>
    public Guid? ContextTenantId => HasPermission(DrillDownPermission) ? _contextTenantId : null;

    /// <inheritdoc />
    public IEnumerable<string> Roles => Id.HasValue ? _roles : [];

    /// <inheritdoc />
    public IEnumerable<string> Permissions => Id.HasValue ? _permissions : [];

    /// <inheritdoc />
    public IReadOnlyDictionary<string, List<string>> RestrictedFields =>
        Id.HasValue ? _restrictedFields : new Dictionary<string, List<string>>();

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> PermissionScopes =>
        Id.HasValue ? _permissionScopes : new Dictionary<string, string>();

    /// <inheritdoc />
    public string? IpAddress { get; private set; }

    /// <inheritdoc />
    public string? UserAgent { get; private set; }

    /// <summary>
    /// Plain set membership. Being a Super User confers nothing here, matching production.
    /// </summary>
    public bool HasPermission(string permission) =>
        Id.HasValue && _permissions.Contains(permission);

    /// <inheritdoc />
    public bool HasRole(string role) => Id.HasValue && _roles.Contains(role);

    /// <inheritdoc />
    public string? GetClaim(string claimType) =>
        _claims.TryGetValue(claimType, out var value) ? value : null;

    /// <summary>
    /// The base permission first, then tenant reachability. System-level (null-tenant)
    /// resources are reachable only by the system protected user.
    /// </summary>
    public bool HasPermissionForTenant(string permission, Guid? targetTenantId)
    {
        if (!HasPermission(permission))
        {
            return false;
        }

        if (IsSystemProtectedUser)
        {
            return true;
        }

        if (!targetTenantId.HasValue)
        {
            return false;
        }

        return CanAccessTenant(targetTenantId);
    }

    /// <inheritdoc />
    public bool CanAccessTenant(Guid? targetTenantId)
    {
        if (!targetTenantId.HasValue)
        {
            return IsSystemProtectedUser;
        }

        if (IsSystemProtectedUser)
        {
            return true;
        }

        if (!TenantId.HasValue && !IsSystemProtectedUser)
        {
            return false;
        }

        if (TenantId == targetTenantId)
        {
            return true;
        }

        return IncludeChildTenants && !string.IsNullOrEmpty(TenantHierarchyPath);
    }
}
