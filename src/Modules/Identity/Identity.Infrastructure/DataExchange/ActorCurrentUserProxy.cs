using Core.Application.Abstractions;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Wraps <see cref="ICurrentUser"/> during bulk data-exchange imports to bind audit tracking to a specific actor and tenant.
/// </summary>
internal sealed class ActorCurrentUserProxy(ICurrentUser inner, Guid actorUserId, Guid tenantId)
    : ICurrentUser
{
    /// <inheritdoc />
    public Guid? Id => actorUserId;

    /// <inheritdoc />
    public string? Username => inner.Username;

    /// <inheritdoc />
    public bool IsAuthenticated => true;

    /// <inheritdoc />
    public bool IsOperationalUser => inner.IsOperationalUser;

    /// <inheritdoc />
    public bool IsSuperUser => inner.IsSuperUser;

    /// <inheritdoc />
    public bool IsSystemProtectedUser => inner.IsSystemProtectedUser;

    /// <inheritdoc />
    public Guid? TenantId => tenantId;

    /// <inheritdoc />
    public Guid? ClaimTenantId => inner.ClaimTenantId ?? tenantId;

    /// <inheritdoc />
    public string? TenantHierarchyPath => inner.TenantHierarchyPath;

    /// <inheritdoc />
    public bool IncludeChildTenants => inner.IncludeChildTenants;

    /// <inheritdoc />
    public Guid? ContextTenantId => tenantId;

    /// <inheritdoc />
    public bool IsMembershipContext => inner.IsMembershipContext;

    /// <inheritdoc />
    public IEnumerable<string> Roles => inner.Roles;

    /// <inheritdoc />
    public IEnumerable<string> Permissions => inner.Permissions;

    /// <inheritdoc />
    public bool HasPermission(string permission) => inner.HasPermission(permission);

    /// <inheritdoc />
    public bool HasPermissionForTenant(string permission, Guid? targetTenantId) =>
        inner.HasPermissionForTenant(permission, targetTenantId);

    /// <inheritdoc />
    public bool CanAccessTenant(Guid? targetTenantId) => inner.CanAccessTenant(targetTenantId);

    /// <inheritdoc />
    public bool HasRole(string role) => inner.HasRole(role);

    /// <inheritdoc />
    public string? GetClaim(string claimType) => inner.GetClaim(claimType);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, List<string>> RestrictedFields => inner.RestrictedFields;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> PermissionScopes => inner.PermissionScopes;

    /// <inheritdoc />
    public string? IpAddress => inner.IpAddress;

    /// <inheritdoc />
    public string? UserAgent => inner.UserAgent;
}
