using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// No-op implementation of <see cref="IAdminPermissionCache"/> for non-Identity containers.
/// All methods return empty results — the permission system is only meaningful
/// in the Identity module where the real <c>AdminPermissionCache</c> replaces this.
/// </summary>
public sealed class NullAdminPermissionCache : IAdminPermissionCache
{
    public Task<HashSet<string>> GetPermissionsAsync(
        Guid adminId,
        CancellationToken ct = default
    ) => Task.FromResult(new HashSet<string>());

    public Task<IReadOnlyList<string>> GetRolesAsync(
        Guid adminId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

    public Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
        Guid adminId,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<string, List<string>>>(
            new Dictionary<string, List<string>>()
        );

    public Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
        Guid adminId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

    public Task<bool> GetIsSystemProtectedAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    public Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(
        CancellationToken ct = default
    ) => Task.FromResult(new HashSet<string>());

    public Task<Guid?> GetDefaultTenantIdAsync(
        CancellationToken ct = default
    ) => Task.FromResult<Guid?>(null);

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

    public void PrimeCache(
        Guid adminId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedAdmin = false
    )
    { }

    public void InvalidateAdmin(Guid adminId) { }

    public void InvalidateByRole(Guid roleId) { }

    public void InvalidateAll() { }
}
