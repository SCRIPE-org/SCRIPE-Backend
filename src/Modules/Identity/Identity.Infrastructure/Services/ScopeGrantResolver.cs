using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Identity-side implementation of <see cref="IScopeGrantResolver"/> for fine-grained scoped permission resolution.
/// Resolves a permission code (e.g. "users.view") to a Permission id, then looks up any active
/// ScopeGrant for the admin against that permission. Kept in Identity.Infrastructure — not
/// Core.Infrastructure — because Core cannot reference Identity's schema directly; DataScopeService
/// consumes this only through the Core.Application.Abstractions.IScopeGrantResolver interface.
/// </summary>
public class ScopeGrantResolver : IScopeGrantResolver
{
    private readonly IScopeGrantRepository _scopeGrants;
    private readonly IPermissionRepository _permissions;

    public ScopeGrantResolver(IScopeGrantRepository scopeGrants, IPermissionRepository permissions)
    {
        _scopeGrants = scopeGrants;
        _permissions = permissions;
    }

    public async Task<ActiveScopeGrant?> GetActiveGrantAsync(
        Guid adminId,
        string permissionCode,
        CancellationToken ct = default
    )
    {
        var parts = permissionCode.Split('.', 2);
        if (parts.Length != 2)
        {
            return null;
        }

        var permission = await _permissions.GetByCodeAsync(parts[0], parts[1], ct);
        if (permission is null)
        {
            return null;
        }

        var grant = await _scopeGrants.GetActiveGrantAsync(adminId, permission.Id, ct);
        return grant is null ? null : new ActiveScopeGrant(grant.Scope, grant.ExpiresAt);
    }
}
