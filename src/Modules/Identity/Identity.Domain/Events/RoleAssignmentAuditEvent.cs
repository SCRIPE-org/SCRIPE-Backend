namespace Identity.Domain.Events;

/// <summary>
/// Audit event raised when a role is assigned to a user.
/// </summary>
/// <param name="UserId">The identifier of the user receiving the role.</param>
/// <param name="RoleId">The identifier of the assigned role.</param>
/// <param name="TenantId">The optional tenant context for the assignment.</param>
/// <param name="InheritToChildren">Whether the role assignment inherits to child tenants.</param>
/// <param name="ExpiresAt">Optional UTC expiration timestamp of the assignment.</param>
/// <param name="AssignedBy">The optional identifier of the actor who assigned the role.</param>
/// <param name="OccurredAt">The UTC timestamp when the assignment occurred.</param>
public sealed record RoleAssignmentAuditEvent(
    Guid UserId,
    Guid RoleId,
    Guid? TenantId,
    bool InheritToChildren,
    DateTime? ExpiresAt,
    Guid? AssignedBy,
    DateTime OccurredAt
);
