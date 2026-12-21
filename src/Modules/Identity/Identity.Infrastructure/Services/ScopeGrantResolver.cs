using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Identity-side implementation of <see cref="IScopeGrantResolver"/> for fine-grained scoped permission resolution.
/// Resolves a permission code (e.g. "customer-accounts.view") to a Permission id, then looks up any active
/// ScopeGrant for the admin against that permission. Kept in Identity.Infrastructure — not
/// Core.Infrastructure — because Core cannot reference Identity's schema directly; DataScopeService
/// consumes this only through the Core.Application.Abstractions.IScopeGrantResolver interface.
/// </summary>
public class ScopeGrantResolver : IScopeGrantResolver
{
    private readonly IScopeGrantRepository _scopeGrants;
    private readonly IPermissionRepository _permissions;

    /// <summary>
    /// Initializes a new instance of <see cref="ScopeGrantResolver"/>.
    /// </summary>
    public ScopeGrantResolver(IScopeGrantRepository scopeGrants, IPermissionRepository permissions)
    {
        _scopeGrants = scopeGrants;
        _permissions = permissions;
    }

    /// <inheritdoc />
    public async Task<ActiveScopeGrant?> GetActiveGrantAsync(
        Guid adminId,
        string permissionCode,
        CancellationToken ct = default
    )
    {
        var lastDot = permissionCode.LastIndexOf('.');
        if (lastDot <= 0 || lastDot >= permissionCode.Length - 1)
        {
            return null;
        }

        var resource = permissionCode[..lastDot];
        var action = permissionCode[(lastDot + 1)..];
        var permission = await _permissions.GetByCodeAsync(resource, action, ct);
        if (permission is null)
        {
            return null;
        }

        var grant = await _scopeGrants.GetActiveGrantAsync(adminId, permission.Id, ct);
        return grant is null
            ? null
            : new ActiveScopeGrant(grant.Scope, grant.ExpiresAt, grant.RecordScope);
    }
}
