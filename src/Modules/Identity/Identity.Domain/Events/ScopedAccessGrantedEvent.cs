using Core.Domain.Events;

namespace Identity.Domain.Events;

/// <summary>
/// Event raised when an ad-hoc <c>ScopeGrant</c> is issued to a user.
/// </summary>
/// <param name="UserId">The identifier of the user receiving the scoped access grant.</param>
/// <param name="PermissionId">The identifier of the granted permission.</param>
/// <param name="Scope">The target scope expression for the grant.</param>
/// <param name="GrantedByUserId">The identifier of the user who issued the grant.</param>
/// <param name="ExpiresAt">Optional UTC expiration timestamp of the grant.</param>
/// <param name="TenantId">Optional denormalized tenant identifier scoped to the grant.</param>
public sealed record ScopedAccessGrantedEvent(
    Guid UserId,
    Guid PermissionId,
    string Scope,
    Guid GrantedByUserId,
    DateTime? ExpiresAt,
    Guid? TenantId = null
) : DomainEvent;
