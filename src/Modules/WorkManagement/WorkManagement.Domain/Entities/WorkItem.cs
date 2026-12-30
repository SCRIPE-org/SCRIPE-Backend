using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Domain.Entities;

/// <summary>
/// A generic, tenant-scoped unit of work (task) that ANY module can attach to
/// one of its entities. WorkManagement never couples to another module's schema:
/// the owner is referenced polymorphically by a stable entity-type key
/// (from the cross-module Entity-Type Registry, 2A-08) plus the owner entity's
/// id — never a foreign key. Assignee is an Identity actor id reference, not an FK.
/// </summary>
public class WorkItem : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Short task title.</summary>
    public string Title { get; set; } = null!;

    public string? Description { get; set; }

    public WorkItemStatus Status { get; set; } = WorkItemStatus.Todo;
    public WorkItemPriority Priority { get; set; } = WorkItemPriority.Normal;

    /// <summary>Optional due date/time (UTC).</summary>
    public DateTime? DueAt { get; set; }

    /// <summary>
    /// Stable entity-type key of the owning entity this task is about, e.g.
    /// "contacts.person" or "hrms.staff-member" (validated against IEntityTypeRegistry).
    /// Null for a standalone task not attached to any host entity.
    /// </summary>
    public string? OwnerEntityTypeKey { get; set; }

    /// <summary>Id of the owning entity in its own module (no cross-module FK).</summary>
    public Guid? OwnerEntityId { get; set; }

    /// <summary>Identity actor id this task is assigned to (id reference, not FK). Null = unassigned.</summary>
    public Guid? AssignedToId { get; set; }

    /// <summary>When the task moved to a terminal (Done/Cancelled) status.</summary>
    public DateTime? CompletedAt { get; set; }
    // IsActive is inherited from Entity<Guid> (defaults to true); do not redeclare.
}
