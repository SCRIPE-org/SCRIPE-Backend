using System.Security.Claims;
using Core.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace Core.Infrastructure.Services;

/// <summary>
/// Implementation of ICurrentUser using HttpContext
/// </summary>
public class CurrentUserService : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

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

    public Guid? TenantId
    {
        get
        {
            var tenantId = User?.FindFirst("tenantId")?.Value;
            return Guid.TryParse(tenantId, out var result) ? result : null;
        }
    }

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

    public Guid? ContextTenantId
    {
        get
        {
            // Security: Only system admins (SUPER_ADMIN role or no TenantId) can use context tenant
            if (!HasRole("SUPER_ADMIN") && TenantId.HasValue)
                return null;
                
            var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Tenant-Context"];
            var contextTenantStr = header?.ToString();
            
            if (string.IsNullOrEmpty(contextTenantStr))
                return null;
                
            return Guid.TryParse(contextTenantStr, out var result) ? result : null;
        }
    }

    public IEnumerable<string> Roles => User?.FindAll(ClaimTypes.Role).Select(c => c.Value) ?? [];

    public IEnumerable<string> Permissions =>
        User?.FindAll("permission").Select(c => c.Value) ?? [];

    public bool HasPermission(string permission) => Permissions.Contains(permission);

    public bool HasRole(string role) => Roles.Contains(role, StringComparer.OrdinalIgnoreCase);

    public string? GetClaim(string claimType) => User?.FindFirst(claimType)?.Value;
}
