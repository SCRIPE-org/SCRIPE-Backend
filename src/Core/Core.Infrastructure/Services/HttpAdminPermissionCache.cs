using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// HTTP client proxy for IAdminPermissionCache used in microservices deployment mode.
/// Routes calls to the Identity microservice to fetch permissions, roles, and FLS restrictions.
/// </summary>
public class HttpAdminPermissionCache : IAdminPermissionCache
{
    private readonly HttpClient _httpClient;

    public HttpAdminPermissionCache(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<HashSet<string>> GetPermissionsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<HashSet<string>>(
                $"api/v1/Permissions/internal/admin/{adminId}/permissions",
                ct
            );
            return response ?? new HashSet<string>();
        }
        catch
        {
            return new HashSet<string>();
        }
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<List<string>>(
                $"api/v1/Permissions/internal/admin/{adminId}/roles",
                ct
            );
            return response ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    public async Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<Dictionary<string, List<string>>>(
                $"api/v1/Permissions/internal/admin/{adminId}/restricted-fields",
                ct
            );
            return response ?? new Dictionary<string, List<string>>();
        }
        catch
        {
            return new Dictionary<string, List<string>>();
        }
    }

    public async Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<Dictionary<string, string>>(
                $"api/v1/Permissions/internal/admin/{adminId}/permission-scopes",
                ct
            );
            return response ?? new Dictionary<string, string>();
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }

    public async Task<bool> GetIsSystemProtectedAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<bool>(
                $"api/v1/Permissions/internal/admin/{adminId}/is-system-protected",
                ct
            );
            return response;
        }
        catch
        {
            return false;
        }
    }

    public async Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<HashSet<string>>(
                "api/v1/Permissions/internal/platform-only-codes",
                ct
            );
            return response ?? new HashSet<string>();
        }
        catch
        {
            // Fail closed is not possible here without knowing the caller's intent;
            // an empty set simply means the defense-in-depth check is skipped this
            // request — the primary grant-time PlatformOnly filter is unaffected.
            return new HashSet<string>();
        }
    }

    public async Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<Guid?>(
                "api/v1/Permissions/internal/default-tenant-id",
                ct
            );
            return response;
        }
        catch
        {
            return null;
        }
    }

    public void PrimeCache(
        Guid adminId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedAdmin = false
    ) { }

    public void InvalidateAdmin(Guid adminId) { }

    public void InvalidateByRole(Guid roleId) { }

    public void InvalidateAll() { }

    public bool TryGetCachedPermissions(Guid adminId, out HashSet<string>? permissions)
    {
        permissions = null;
        return false;
    }

    public bool TryGetCachedRoles(Guid adminId, out IReadOnlyList<string>? roles)
    {
        roles = null;
        return false;
    }

    public bool TryGetCachedIsSystemProtectedAdmin(Guid adminId, out bool isSystemProtected)
    {
        isSystemProtected = false;
        return false;
    }

    public bool TryGetCachedDefaultTenantId(out Guid? tenantId)
    {
        tenantId = null;
        return false;
    }
}
