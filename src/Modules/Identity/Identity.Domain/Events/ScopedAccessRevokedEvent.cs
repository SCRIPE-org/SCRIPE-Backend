using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when an active <c>ScopeGrant</c> is revoked.
/// </summary>
/// <param name="AdminId">The identifier of the admin whose grant was revoked.</param>
/// <param name="PermissionId">The identifier of the revoked permission.</param>
/// <param name="RevokedByAdminId">The identifier of the admin who performed the revocation.</param>
/// <param name="TenantId">Optional denormalized tenant identifier scoped to the grant.</param>
public sealed record ScopedAccessRevokedEvent(
    Guid AdminId,
    Guid PermissionId,
    Guid RevokedByAdminId,
    Guid? TenantId = null
) : DomainEvent;
