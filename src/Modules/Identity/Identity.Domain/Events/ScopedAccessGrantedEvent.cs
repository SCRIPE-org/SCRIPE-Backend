using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when an ad-hoc <c>ScopeGrant</c> is issued to an admin.
/// </summary>
/// <param name="AdminId">The identifier of the admin receiving the scoped access grant.</param>
/// <param name="PermissionId">The identifier of the granted permission.</param>
/// <param name="Scope">The target scope expression for the grant.</param>
/// <param name="GrantedByAdminId">The identifier of the admin who issued the grant.</param>
/// <param name="ExpiresAt">Optional UTC expiration timestamp of the grant.</param>
/// <param name="TenantId">Optional denormalized tenant identifier scoped to the grant.</param>
public sealed record ScopedAccessGrantedEvent(
    Guid AdminId,
    Guid PermissionId,
    string Scope,
    Guid GrantedByAdminId,
    DateTime? ExpiresAt,
    Guid? TenantId = null
) : DomainEvent;
