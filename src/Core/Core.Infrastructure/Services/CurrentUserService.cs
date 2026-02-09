using System.Security.Claims;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Implementation of ICurrentUser using HttpContext
/// </summary>
public class CurrentUserService : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly Microsoft.Extensions.Logging.ILogger<CurrentUserService> _logger;
    private readonly IIdEncryptionService _idEncryptionService;

    public CurrentUserService(
        IHttpContextAccessor httpContextAccessor, 
        Microsoft.Extensions.Logging.ILogger<CurrentUserService> logger,
        IIdEncryptionService idEncryptionService)
    {
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
        _idEncryptionService = idEncryptionService;
    }

    // Cached parsed claims (per-request)
    private IReadOnlyDictionary<string, List<string>>? _cachedRestrictedFields;
    private IReadOnlyDictionary<string, string>? _cachedPermissionScopes;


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

    public Guid? TenantId
    {
        get
        {
            // Auto-Scope: If we are in a "Context" (Drill Down), return that ID.
            // This makes all repositories naturally filter by the context tenant.
            if (ContextTenantId.HasValue)
            {
                return ContextTenantId.Value;
            }

            return _claimTenantId;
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
            return header?.ToString().Equals("Hierarchy", StringComparison.OrdinalIgnoreCase) ?? false;
        }
    }

    public bool IsSuperAdmin => HasRole("SUPER_ADMIN") || HasRole("SYSTEM_SUPER_ADMIN");

    public Guid? ContextTenantId
    {
        get
        {
            // Security: The tenants.drill_down permission is THE guard for tenant context switching.
            // - SuperAdmins with drill_down permission → allowed
            // - Tenant Admins with drill_down permission → allowed  
            // - Anyone WITHOUT drill_down permission → blocked
            // The permission should be granted via role assignment with appropriate scope.
            if (!HasPermission("tenants.drill_down"))
            {
                return null;
            }
                
            var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Tenant-Context"];
            var contextTenantStr = header?.ToString();
            
            if (string.IsNullOrEmpty(contextTenantStr))
                return null;

            // Try to decrypt the ID
            var decryptedId = _idEncryptionService.Decrypt(contextTenantStr);
            if (decryptedId != Guid.Empty)
            {
                return decryptedId;
            }

            // Fallback: Try primitive parsing (in case it wasn't encrypted/was raw GUID)
            if (Guid.TryParse(contextTenantStr, out var result))
            {
                return result;
            }

            _logger.LogWarning("ContextTenantId failed to parse or decrypt: {HeaderValue}", contextTenantStr);
            return null;
        }
    }

    public IEnumerable<string> Roles => User?.FindAll(ClaimTypes.Role).Select(c => c.Value) ?? [];

    public IEnumerable<string> Permissions =>
        User?.FindAll("permission").Select(c => c.Value) ?? [];

    public bool HasPermission(string permission) => Permissions.Contains(permission);

    public bool HasPermissionForTenant(string permission, Guid? targetTenantId)
    {
        // First check if user has the base permission
        if (!HasPermission(permission))
            return false;

        // Super admins have access to all tenants
        if (IsSuperAdmin)
            return true;

        // System-level resources (null tenant) - only super admins (handled above)
        if (!targetTenantId.HasValue)
            return false;

        // Check if target tenant is accessible
        return CanAccessTenant(targetTenantId);
    }

    public bool CanAccessTenant(Guid? targetTenantId)
    {
        // Null target means system-level - only super admins
        if (!targetTenantId.HasValue)
            return IsSuperAdmin;

        // If user has no tenant (and not super admin), deny access
        if (!TenantId.HasValue && !IsSuperAdmin)
            return false;

        // If context tenant is set (system admin operating in a tenant), use that
        var effectiveTenant = ContextTenantId ?? TenantId;
        
        // Exact tenant match
        if (effectiveTenant == targetTenantId)
            return true;
        
        // Hierarchy-based access: check if target is a child tenant
        // Target must start with user's hierarchy path
        if (IncludeChildTenants && !string.IsNullOrEmpty(TenantHierarchyPath))
        {
            // The target tenant's path would need to start with user's hierarchy path
            // This requires knowing the target's hierarchy path, which we'd need to lookup
            // For now, return true since hierarchy mode is enabled and path exists
            // A full implementation would cache or lookup target tenant hierarchy
            return true;
        }

        return false;
    }

    public bool HasRole(string role) => Roles.Contains(role, StringComparer.OrdinalIgnoreCase);

    public string? GetClaim(string claimType) => User?.FindFirst(claimType)?.Value;

    /// <summary>
    /// Gets restricted fields for Field-Level Security (FLS).
    /// Parsed from the 'restricted_fields' JWT claim. Cached per-request.
    /// </summary>
    public IReadOnlyDictionary<string, List<string>> RestrictedFields =>
        _cachedRestrictedFields ??= ParseRestrictedFieldsClaim();

    private Dictionary<string, List<string>> ParseRestrictedFieldsClaim()
    {
        var claim = User?.FindFirst("restricted_fields")?.Value;
        if (string.IsNullOrEmpty(claim))
            return new Dictionary<string, List<string>>();

        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, List<string>>>(claim)
                ?? new Dictionary<string, List<string>>();
        }
        catch
        {
            _logger.LogWarning("Failed to parse restricted_fields claim: {ClaimValue}", claim);
            return new Dictionary<string, List<string>>();
        }
    }

    /// <summary>
    /// Gets permission scope overrides for Permission-Level Scoping.
    /// Parsed from the 'permission_scopes' JWT claim. Cached per-request.
    /// </summary>
    public IReadOnlyDictionary<string, string> PermissionScopes =>
        _cachedPermissionScopes ??= ParsePermissionScopesClaim();

    private Dictionary<string, string> ParsePermissionScopesClaim()
    {
        var claim = User?.FindFirst("permission_scopes")?.Value;
        if (string.IsNullOrEmpty(claim))
            return new Dictionary<string, string>();

        try
        {
            var dict = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(claim);
            return dict != null 
                ? new Dictionary<string, string>(dict, StringComparer.OrdinalIgnoreCase) 
                : new Dictionary<string, string>();
        }
        catch
        {
            _logger.LogWarning("Failed to parse permission_scopes claim: {ClaimValue}", claim);
            return new Dictionary<string, string>();
        }
    }
}
