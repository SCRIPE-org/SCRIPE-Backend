using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when an active <c>ScopeGrant</c> is revoked.
/// </summary>
/// <param name="UserId">The identifier of the user whose grant was revoked.</param>
/// <param name="PermissionId">The identifier of the revoked permission.</param>
/// <param name="RevokedByUserId">The identifier of the user who performed the revocation.</param>
/// <param name="TenantId">Optional denormalized tenant identifier scoped to the grant.</param>
public sealed record ScopedAccessRevokedEvent(
    Guid UserId,
    Guid PermissionId,
    Guid RevokedByUserId,
    Guid? TenantId = null
) : DomainEvent;
