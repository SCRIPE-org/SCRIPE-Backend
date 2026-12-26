using Core.Application.Authorization;

namespace Core.Application.Abstractions;

/// <summary>
/// Current user context - provides information about the authenticated user
/// </summary>
public interface ICurrentUser
{
    /// <summary>
    /// User or CustomerAccount ID
    /// </summary>
    Guid? Id { get; }

    /// <summary>
    /// Username
    /// </summary>
    string? Username { get; }

    /// <summary>
    /// Is the user authenticated
    /// </summary>
    bool IsAuthenticated { get; }

    /// <summary>
    /// Is the user an admin (vs a client user)
    /// </summary>
    bool IsAdmin { get; }

    /// <summary>
    /// Is the user a super admin (SYSTEM_SUPER_ADMIN or SUPER_ADMIN)
    /// </summary>
    bool IsSuperAdmin { get; }

    /// <summary>
    /// Whether this admin is the ONE system protected admin who bypasses all
    /// permissions, features, tenant isolation, and field-level security.
    /// True only when: admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null.
    /// Loaded from server-side cache (not JWT claims).
    /// </summary>
    bool IsSystemProtectedAdmin { get; }

    /// <summary>
    /// Admin's primary tenant ID (null for global admins)
    /// Context-aware: returns ContextTenantId if set, otherwise the JWT claim.
    /// </summary>
    Guid? TenantId { get; }

    /// <summary>
    /// Admin's raw tenant ID from JWT claim (immutable "Home" tenant).
    /// Use this for structural operations like creating tenants or viewing hierarchy.
    /// </summary>
    Guid? ClaimTenantId { get; }

    /// <summary>
    /// Admin's tenant hierarchy path (e.g. /root-id/child-id/)
    /// </summary>
    string? TenantHierarchyPath { get; }

    /// <summary>
    /// Whether to include child tenants in data queries.
    /// Triggered by 'X-Tenant-Scope: Hierarchy' header.
    /// </summary>
    bool IncludeChildTenants { get; }

    /// <summary>
    /// Optional tenant context override from X-Tenant-Context header.
    /// Allows system admins to operate within a specific tenant's scope.
    /// </summary>
    Guid? ContextTenantId { get; }

    /// <summary>
    /// Whether the active <see cref="ContextTenantId"/> was established via a standing
    /// tenant membership (<c>MembershipMode</c>) rather than parent/platform drill-down.
    /// Standing membership grants access solely to the explicit member tenant, never descendants.
    /// </summary>
    bool IsMembershipContext => false;

    /// <summary>
    /// The effective tenant ID for data operations.
    /// Returns ContextTenantId if set (for system admins), otherwise TenantId.
    /// </summary>
    Guid? EffectiveTenantId => ContextTenantId ?? TenantId;

    /// <summary>
    /// Admin's role codes
    /// </summary>
    IEnumerable<string> Roles { get; }

    /// <summary>
    /// Admin's permission codes (resource.action format)
    /// </summary>
    IEnumerable<string> Permissions { get; }

    /// <summary>
    /// Check if current admin has a specific permission
    /// </summary>
    bool HasPermission(string permission);

    /// <summary>
    /// Check if current admin has a specific permission with scope enforcement for a target tenant.
    /// Returns true if the user can perform the permission action on resources belonging to targetTenantId.
    /// </summary>
    /// <param name="permission">Permission code (e.g., "users.view")</param>
    /// <param name="targetTenantId">The tenant ID of the resource being accessed (null for system-level resources)</param>
    /// <returns>True if access is allowed based on permission scope</returns>
    bool HasPermissionForTenant(string permission, Guid? targetTenantId);

    /// <summary>
    /// Check if the specified tenant is accessible by the current user (within hierarchy or own tenant)
    /// </summary>
    bool CanAccessTenant(Guid? targetTenantId);

    /// <summary>
    /// Check if current admin has a specific role
    /// </summary>
    bool HasRole(string role);

    /// <summary>
    /// Gets the user ID for auditing, returns null if not authenticated
    /// </summary>
    Guid? UserIdOrDefault => Id;

    /// <summary>
    /// Gets a specific claim value by type
    /// </summary>
    string? GetClaim(string claimType);

    /// <summary>
    /// The preferred language of the authenticated user (e.g. "en", "ar").
    /// Falls back to "en" if no language claim is present.
    /// </summary>
    string? Language => GetClaim("language") ?? "en";

    /// <summary>
    /// Gets restricted fields for Field-Level Security (FLS).
    /// Dictionary key is the resource name (e.g., "admins"), value is the list of restricted field names.
    /// </summary>
    IReadOnlyDictionary<string, List<string>> RestrictedFields { get; }

    /// <summary>
    /// Gets permission scope overrides for inter-tenant Permission-Level Scoping.
    /// Dictionary key is the permission code (e.g., "products.view"), value is the tenant scope override (e.g., "all_tenants").
    /// </summary>
    IReadOnlyDictionary<string, string> PermissionScopes { get; }

    /// <summary>
    /// Gets canonical intra-tenant per-action record scopes (Option D Axis 2, e.g. "own", "team", "managed_teams", "tenant_all").
    /// Dictionary key is the permission code (e.g., "crm.opportunities.view").
    /// </summary>
    IReadOnlyDictionary<string, string> PermissionRecordScopes =>
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets indivisible 8-tuple <see cref="BoundGrant"/> records resolved for the authenticated principal.
    /// Consumers MUST evaluate these via <see cref="IBoundGrantEvaluator"/> in Disjunctive Normal Form (DNF)
    /// rather than flattening scopes across tenant/org/resource boundaries.
    /// </summary>
    IReadOnlyList<BoundGrant> BoundGrants => Array.Empty<BoundGrant>();

    /// <summary>
    /// Client IP address from HttpContext.Connection.RemoteIpAddress.
    /// Available in all handlers via DI — no need to pass through commands.
    /// </summary>
    string? IpAddress { get; }

    /// <summary>
    /// Client User-Agent header from the HTTP request.
    /// Useful for DeviceInfo on RefreshToken and audit trails.
    /// </summary>
    string? UserAgent { get; }

    /// <summary>
    /// Identifier of the administrator currently impersonating this session, parsed from the signed <c>imp</c> JWT claim.
    /// </summary>
    Guid? ImpersonatorAdminId => null;

    /// <summary>
    /// Whether the current session is an active administrator impersonation session.
    /// </summary>
    bool IsImpersonating => ImpersonatorAdminId.HasValue;

    /// <summary>
    /// Whether the current principal carries the <c>mcp=true</c> must-change-password claim.
    /// </summary>
    bool MustChangePassword =>
        string.Equals(GetClaim("mcp"), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the current principal carries the <c>mfa_enroll=true</c> mandatory 2FA enrollment claim.
    /// </summary>
    bool RequireMfaEnrollment =>
        string.Equals(GetClaim("mfa_enroll"), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether the current request is authenticated via a Personal Access Token (<c>auth_method=pat</c>).
    /// </summary>
    bool IsPersonalAccessToken =>
        string.Equals(GetClaim("auth_method"), "pat", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Deterministic scope fingerprint for Personal Access Token sessions so different PAT scopes never collide in cache.
    /// </summary>
    string? PatScopeKey => null;
}
