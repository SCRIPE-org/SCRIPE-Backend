namespace Identity.Domain.Events;

/// <summary>
/// Audit event raised when a role lifecycle change occurs (create, update, or delete).
/// </summary>
/// <param name="RoleId">The identifier of the affected role.</param>
/// <param name="RoleCode">The code of the affected role.</param>
/// <param name="Action">The lifecycle action performed (<c>Created</c>, <c>Updated</c>, or <c>Deleted</c>).</param>
/// <param name="TenantId">The optional owning tenant identifier.</param>
/// <param name="Priority">The optional role priority value.</param>
/// <param name="OldName">The previous role name, if renamed.</param>
/// <param name="NewName">The new role name, if created or renamed.</param>
/// <param name="PerformedBy">The optional identifier of the actor who performed the action.</param>
/// <param name="OccurredAt">The UTC timestamp when the lifecycle event occurred.</param>
public sealed record RoleLifecycleAuditEvent(
    Guid RoleId,
    string RoleCode,
    string Action,
    Guid? TenantId,
    int? Priority,
    string? OldName,
    string? NewName,
    Guid? PerformedBy,
    DateTime OccurredAt
);
