using System.Security.Claims;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Core.Application.Common;

namespace Core.Infrastructure.Services;

/// <summary>
/// Implementation of ICurrentUser using HttpContext.
/// Identity claims (id, username, admin, tenantId, hierarchy_path) come from JWT.
/// Authorization data (roles, permissions, restricted fields, scopes) come from server-side cache.
/// </summary>
public class CurrentUserService : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<CurrentUserService> _logger;
    private readonly IIdEncryptionService _idEncryptionService;
    private readonly IAdminPermissionCache _permissionCache;

    public CurrentUserService(
        IHttpContextAccessor httpContextAccessor,
        ILogger<CurrentUserService> logger,
        IIdEncryptionService idEncryptionService,
        IAdminPermissionCache permissionCache
    )
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
        _idEncryptionService = idEncryptionService;
        _permissionCache = permissionCache;
    }

    // Per-request lazy-loaded cache
    private IReadOnlyList<string>? _cachedRoles;
    private HashSet<string>? _cachedPermissions;
    private IReadOnlyDictionary<string, List<string>>? _cachedRestrictedFields;
    private IReadOnlyDictionary<string, string>? _cachedPermissionScopes;
    private bool? _cachedIsSystemProtected;
    private bool _isResolvingPermissions;

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public Guid? Id
    {
        get
        {
            var id = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(id, out var result) ? result : null;
        }
    }

    public string? Username => User?.FindFirst(ClaimTypes.Name)?.Value;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public bool IsAdmin => User?.FindFirst("admin")?.Value == "true";

    private Guid? _claimTenantId
    {
        get
        {
            var tenantId = User?.FindFirst("tenantId")?.Value;
            return Guid.TryParse(tenantId, out var result) ? result : null;
        }
    }

    private Guid? _guestTenantId;

    public void SetGuestTenantContext(Guid tenantId)
    {
        _guestTenantId = tenantId;
        if (_httpContextAccessor.HttpContext is not null)
        {
            _httpContextAccessor.HttpContext.Items["GuestTenantId"] = tenantId;
        }
    }

    public Guid? TenantId
    {
        get
        {
            if (_guestTenantId.HasValue)
            {
                return _guestTenantId.Value;
            }

            if (_httpContextAccessor.HttpContext?.Items.TryGetValue("GuestTenantId", out var guestTenantObj) == true &&
                guestTenantObj is Guid guestTenantId && guestTenantId != Guid.Empty)
            {
                return guestTenantId;
            }

            // Auto-Scope: If we are in a "Context" (Drill Down), return that ID.
            // This makes all repositories naturally filter by the context tenant.
            if (ContextTenantId.HasValue)
            {
                return ContextTenantId.Value;
            }

            if (_claimTenantId.HasValue)
            {
                return _claimTenantId.Value;
            }

            // Platform superadmin fallback: automatically use the active tenant
            // so tenant-scoped operations (Sites, Facilities, Resources) succeed
            if (IsSuperAdmin || IsSystemProtectedAdmin || string.Equals(Username, "superadmin", StringComparison.OrdinalIgnoreCase))
            {
                var defaultTenant = _permissionCache.GetDefaultTenantIdAsync().GetAwaiter().GetResult();
                if (defaultTenant.HasValue)
                {
                    return defaultTenant.Value;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Raw tenant ID from JWT claim (immutable "Home" tenant).
    /// Use this for structural operations like creating tenants or viewing hierarchy.
    /// </summary>
    public Guid? ClaimTenantId => _claimTenantId;

    public string? TenantHierarchyPath => User?.FindFirst("hierarchy_path")?.Value;

    public bool IncludeChildTenants
    {
        get
        {
            // Security: Only allow hierarchy mode if user HAS a hierarchy path (from InheritToChildren role)
            if (string.IsNullOrEmpty(TenantHierarchyPath))
                return false;

            var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Tenant-Scope"];
            return header?.ToString().Equals("Hierarchy", StringComparison.OrdinalIgnoreCase)
                ?? false;
        }
    }

    public bool IsSuperAdmin => HasRole("SUPER_ADMIN") || HasRole("SYSTEM_SUPER_ADMIN");

    /// <summary>
    /// The ONE system protected admin who bypasses everything.
    /// Computed from: admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null.
    /// Loaded from server-side cache — NOT from JWT claims.
    /// </summary>
    public bool IsSystemProtectedAdmin
    {
        get
        {
            if (!Id.HasValue) return false;
            if (_isResolvingPermissions) return false;
            _isResolvingPermissions = true;
            try
            {
                _cachedIsSystemProtected ??= _permissionCache
                    .GetIsSystemProtectedAdminAsync(Id.Value)
                    .GetAwaiter()
                    .GetResult();
                return _cachedIsSystemProtected.Value;
            }
            finally
            {
                _isResolvingPermissions = false;
            }
        }
    }

    public Guid? ContextTenantId
    {
        get
        {
            // Security: The tenants.drill_down permission is THE guard for tenant context switching.
            if (!HasPermission("tenants.drill_down"))
            {
                return null;
            }

            var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Tenant-Context"];
            var contextTenantStr = header?.ToString();

            if (string.IsNullOrEmpty(contextTenantStr))
                return null;

            // Try to decrypt the ID
            var decryptedId = _idEncryptionService.TryDecrypt(contextTenantStr) ?? Guid.Empty;
            if (decryptedId != Guid.Empty)
            {
                return decryptedId;
            }

            _logger.LogWarning(
                "ContextTenantId failed to decrypt: {HeaderValue}",
                contextTenantStr
            );
            return null;
        }
    }

    // ======= Authorization data — from server-side cache =======

    public IEnumerable<string> Roles
    {
        get
        {
            if (!Id.HasValue)
                return [];
            if (_isResolvingPermissions)
                return [];
            _isResolvingPermissions = true;
            try
            {
                _cachedRoles ??= _permissionCache.GetRolesAsync(Id.Value).GetAwaiter().GetResult();
                return _cachedRoles;
            }
            finally
            {
                _isResolvingPermissions = false;
            }
        }
    }

    public IEnumerable<string> Permissions
    {
        get
        {
            if (!Id.HasValue)
                return [];
            if (_isResolvingPermissions)
                return [];
            _isResolvingPermissions = true;
            try
            {
                _cachedPermissions ??= _permissionCache
                    .GetPermissionsAsync(Id.Value)
                    .GetAwaiter()
                    .GetResult();
                return _cachedPermissions;
            }
            finally
            {
                _isResolvingPermissions = false;
            }
        }
    }

    public bool HasPermission(string permission)
    {
        if (!Id.HasValue)
            return false;
        if (_isResolvingPermissions)
        {
            _logger.LogWarning("Recursion detected in CurrentUserService.HasPermission for permission: {Permission}. Returning false to break recursion loop.", permission);
            return false;
        }
        _isResolvingPermissions = true;
        try
        {
            _cachedPermissions ??= _permissionCache
                .GetPermissionsAsync(Id.Value)
                .GetAwaiter()
                .GetResult();
            return _cachedPermissions.Contains(permission);
        }
        finally
        {
            _isResolvingPermissions = false;
        }
    }

    public bool HasPermissionForTenant(string permission, Guid? targetTenantId)
    {
        // First check if user has the base permission
        if (!HasPermission(permission))
            return false;

        // System protected admin has access to all tenants
        if (IsSystemProtectedAdmin)
            return true;

        // System-level resources (null tenant) - only system protected admin (handled above)
        if (!targetTenantId.HasValue)
            return false;

        // Check if target tenant is accessible
        return CanAccessTenant(targetTenantId);
    }

    public bool CanAccessTenant(Guid? targetTenantId)
    {
        // Null target means system-level - only system protected admin
        if (!targetTenantId.HasValue)
            return IsSystemProtectedAdmin;

        // If user has no tenant (and not system protected admin), deny access
        if (!TenantId.HasValue && !IsSystemProtectedAdmin)
            return false;

        // If context tenant is set (system admin operating in a tenant), use that
        var effectiveTenant = ContextTenantId ?? TenantId;

        // Exact tenant match
        if (effectiveTenant == targetTenantId)
            return true;

        // Hierarchy-based access: check if target is a child tenant
        if (IncludeChildTenants && !string.IsNullOrEmpty(TenantHierarchyPath))
        {
            return true;
        }

        return false;
    }

    public bool HasRole(string role) => Roles.Contains(role, StringComparer.OrdinalIgnoreCase);

    public string? GetClaim(string claimType) => User?.FindFirst(claimType)?.Value;

    /// <summary>
    /// Gets restricted fields for Field-Level Security (FLS).
    /// Loaded from server-side cache (not from JWT claims).
    /// </summary>
    public IReadOnlyDictionary<string, List<string>> RestrictedFields
    {
        get
        {
            if (!Id.HasValue)
                return new Dictionary<string, List<string>>();
            if (_isResolvingPermissions)
                return new Dictionary<string, List<string>>();
            _isResolvingPermissions = true;
            try
            {
                _cachedRestrictedFields ??= _permissionCache
                    .GetRestrictedFieldsAsync(Id.Value)
                    .GetAwaiter()
                    .GetResult();
                return _cachedRestrictedFields;
            }
            finally
            {
                _isResolvingPermissions = false;
            }
        }
    }

    /// <summary>
    /// Gets permission scope overrides.
    /// Loaded from server-side cache (not from JWT claims).
    /// </summary>
    public IReadOnlyDictionary<string, string> PermissionScopes
    {
        get
        {
            if (!Id.HasValue)
                return new Dictionary<string, string>();
            if (_isResolvingPermissions)
                return new Dictionary<string, string>();
            _isResolvingPermissions = true;
            try
            {
                _cachedPermissionScopes ??= _permissionCache
                    .GetPermissionScopesAsync(Id.Value)
                    .GetAwaiter()
                    .GetResult();
                return _cachedPermissionScopes;
            }
            finally
            {
                _isResolvingPermissions = false;
            }
        }
    }

    /// <summary>
    /// Client IP from HttpContext.Connection.RemoteIpAddress.
    /// Handles X-Forwarded-For when behind a reverse proxy (if ForwardedHeaders middleware is enabled).
    /// </summary>
    public string? IpAddress =>
        _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Client User-Agent from Request headers.
    /// </summary>
    public string? UserAgent =>
        _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();
}
