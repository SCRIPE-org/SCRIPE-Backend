namespace Identity.Domain.Events;

/// <summary>
/// Audit event raised when an admin's roles are synced (Nuke &amp; Pave pattern).
/// Provides a diff of added and removed roles for clean audit trails.
/// </summary>
/// <param name="AdminId">The identifier of the admin whose roles were synchronized.</param>
/// <param name="AddedRoleIds">The role identifiers added during synchronization.</param>
/// <param name="RemovedRoleIds">The role identifiers removed during synchronization.</param>
/// <param name="PerformedBy">The optional identifier of the actor who performed the sync.</param>
/// <param name="OccurredAt">The UTC timestamp when the synchronization occurred.</param>
public sealed record AdminRolesSyncAuditEvent(
    Guid AdminId,
    IReadOnlyList<Guid> AddedRoleIds,
    IReadOnlyList<Guid> RemovedRoleIds,
    Guid? PerformedBy,
    DateTime OccurredAt
);
