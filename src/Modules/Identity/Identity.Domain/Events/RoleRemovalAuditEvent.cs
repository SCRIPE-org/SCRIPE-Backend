namespace Identity.Domain.Events;

/// <summary>
/// Audit event raised when a role is removed from an admin.
/// </summary>
/// <param name="AdminId">The identifier of the admin whose role was removed.</param>
/// <param name="RoleId">The identifier of the removed role.</param>
/// <param name="TenantId">The optional tenant context for the removal.</param>
/// <param name="RemovedBy">The optional identifier of the actor who removed the role.</param>
/// <param name="OccurredAt">The UTC timestamp when the removal occurred.</param>
public sealed record RoleRemovalAuditEvent(
    Guid AdminId,
    Guid RoleId,
    Guid? TenantId,
    Guid? RemovedBy,
    DateTime OccurredAt
);
