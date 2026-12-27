using Core.Application.Abstractions;

namespace Core.Infrastructure.Services;

/// <summary>
/// No-op implementation of <see cref="IUserPermissionCache"/> for non-Identity containers.
/// All methods return empty results — the permission system is only meaningful
/// in the Identity module where the real <c>UserPermissionCache</c> replaces this.
/// </summary>
public sealed class NullUserPermissionCache : IUserPermissionCache
{
    public Task<HashSet<string>> GetPermissionsAsync(
        Guid userId,
        CancellationToken ct = default
    ) => Task.FromResult(new HashSet<string>());

    public Task<IReadOnlyList<string>> GetRolesAsync(
        Guid userId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());

    public Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
        Guid userId,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<string, List<string>>>(
            new Dictionary<string, List<string>>()
        );

    public Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
        Guid userId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>());

    public Task<bool> GetIsSystemProtectedUserAsync(
        Guid userId,
        CancellationToken ct = default
    ) => Task.FromResult(false);

    public Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(
        CancellationToken ct = default
    ) => Task.FromResult(new HashSet<string>());

    public Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default) =>
        Task.FromResult<Guid?>(null);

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
}
