using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace Core.Infrastructure.Services;

/// <summary>
/// HTTP client proxy for IUserPermissionCache used in microservices deployment mode.
/// Routes calls to the Identity microservice to fetch permissions, roles, and FLS restrictions.
/// </summary>
public class HttpUserPermissionCache : IUserPermissionCache
{
    private readonly HttpClient _httpClient;

    public HttpUserPermissionCache(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<HashSet<string>> GetPermissionsAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<HashSet<string>>(
                $"api/v1/Permissions/internal/user/{userId}/permissions",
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
        Guid userId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<List<string>>(
                $"api/v1/Permissions/internal/user/{userId}/roles",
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
        Guid userId,
        CancellationToken ct = default
    )
    {
        const string unavailable = "Field restriction service unavailable.";
        try
        {
            ct.ThrowIfCancellationRequested();
            var response = await _httpClient.GetFromJsonAsync<Dictionary<string, List<string>>>(
                $"api/v1/Permissions/internal/user/{userId}/restricted-fields",
                ct
            );
            // Only an actual empty object means the actor has no field masks.
            if (
                response is null
                || response.Any(entry =>
                    string.IsNullOrWhiteSpace(entry.Key)
                    || entry.Value is null
                    || entry.Value.Any(string.IsNullOrWhiteSpace)
                )
            )
                throw new ServiceUnavailableException(unavailable);
            return response;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
            when (ex
                    is HttpRequestException
                        or System.Text.Json.JsonException
                        or IOException
                        or OperationCanceledException
                        or TimeoutException
                        or Polly.ExecutionRejectedException
            )
        {
            // A transport timeout is not a client disconnect. The global handler
            // treats nested cancellation exceptions as an aborted request.
            ct.ThrowIfCancellationRequested();
            throw new ServiceUnavailableException(unavailable);
        }
    }

    public async Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<Dictionary<string, string>>(
                $"api/v1/Permissions/internal/user/{userId}/permission-scopes",
                ct
            );
            return response ?? new Dictionary<string, string>();
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }

    public async Task<bool> GetIsSystemProtectedUserAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<bool>(
                $"api/v1/Permissions/internal/user/{userId}/is-system-protected",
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
        Guid userId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedUser = false
    ) { }

    public void InvalidateUser(Guid userId) { }

    public void InvalidateByRole(Guid roleId) { }

    public void InvalidateAll() { }

    public bool TryGetCachedPermissions(Guid userId, out HashSet<string>? permissions)
    {
        permissions = null;
        return false;
    }

    public bool TryGetCachedRoles(Guid userId, out IReadOnlyList<string>? roles)
    {
        roles = null;
        return false;
    }

    public bool TryGetCachedIsSystemProtectedUser(Guid userId, out bool isSystemProtected)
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
