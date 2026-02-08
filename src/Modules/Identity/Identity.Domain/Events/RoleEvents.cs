namespace Identity.Domain.Events;

/// <summary>
/// Audit events for role assignment changes - used for compliance logging.
/// These are separate from the domain events used for event sourcing.
/// </summary>

/// <summary>
/// Audit event raised when a role is assigned to an admin
/// </summary>
public sealed record RoleAssignmentAuditEvent(
    Guid AdminId,
    Guid RoleId,
    Guid? TenantId,
    bool InheritToChildren,
    DateTime? ExpiresAt,
    Guid? AssignedBy,
    DateTime OccurredAt
);

/// <summary>
/// Audit event raised when a role is removed from an admin
/// </summary>
public sealed record RoleRemovalAuditEvent(
    Guid AdminId,
    Guid RoleId,
    Guid? TenantId,
    Guid? RemovedBy,
    DateTime OccurredAt
);

/// <summary>
/// Audit event raised when role permissions are modified
/// </summary>
public sealed record RolePermissionsAuditEvent(
    Guid RoleId,
    IReadOnlyList<Guid> AddedPermissionIds,
    IReadOnlyList<Guid> RemovedPermissionIds,
    Guid? ModifiedBy,
    DateTime OccurredAt
);

/// <summary>
/// Audit event raised when a role lifecycle change occurs (create/update/delete)
/// </summary>
public sealed record RoleLifecycleAuditEvent(
    Guid RoleId,
    string RoleCode,
    string Action, // "Created", "Updated", "Deleted"
    Guid? TenantId,
    int? Priority,
    string? OldName,
    string? NewName,
    Guid? PerformedBy,
    DateTime OccurredAt
);

/// <summary>
/// Audit event raised when an admin's roles are synced (Nuke & Pave pattern).
/// Provides diff of added/removed roles for clean audit trails.
/// </summary>
public sealed record AdminRolesSyncAuditEvent(
    Guid AdminId,
    IReadOnlyList<Guid> AddedRoleIds,
    IReadOnlyList<Guid> RemovedRoleIds,
    Guid? PerformedBy,
    DateTime OccurredAt
);

