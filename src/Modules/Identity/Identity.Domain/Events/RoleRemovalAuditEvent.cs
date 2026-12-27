namespace Identity.Domain.Events;

/// <summary>
/// Audit event raised when a role is removed from a user.
/// </summary>
/// <param name="UserId">The identifier of the user whose role was removed.</param>
/// <param name="RoleId">The identifier of the removed role.</param>
/// <param name="TenantId">The optional tenant context for the removal.</param>
/// <param name="RemovedBy">The optional identifier of the actor who removed the role.</param>
/// <param name="OccurredAt">The UTC timestamp when the removal occurred.</param>
public sealed record RoleRemovalAuditEvent(
    Guid UserId,
    Guid RoleId,
    Guid? TenantId,
    Guid? RemovedBy,
    DateTime OccurredAt
);
