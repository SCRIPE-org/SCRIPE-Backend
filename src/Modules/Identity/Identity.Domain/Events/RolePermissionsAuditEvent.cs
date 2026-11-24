namespace Identity.Domain.Events;

/// <summary>
/// Audit event raised when role permissions are modified.
/// </summary>
/// <param name="RoleId">The identifier of the modified role.</param>
/// <param name="AddedPermissionIds">The permission identifiers added to the role.</param>
/// <param name="RemovedPermissionIds">The permission identifiers removed from the role.</param>
/// <param name="ModifiedBy">The optional identifier of the actor who modified the permissions.</param>
/// <param name="OccurredAt">The UTC timestamp when the modification occurred.</param>
/// <param name="ModifiedPermissionIds">Optional permission identifiers whose scope or field restrictions changed.</param>
public sealed record RolePermissionsAuditEvent(
    Guid RoleId,
    IReadOnlyList<Guid> AddedPermissionIds,
    IReadOnlyList<Guid> RemovedPermissionIds,
    Guid? ModifiedBy,
    DateTime OccurredAt,
    IReadOnlyList<Guid>? ModifiedPermissionIds = null
);
