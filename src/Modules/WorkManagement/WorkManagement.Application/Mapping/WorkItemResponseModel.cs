using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.Mapping;

/// <summary>
/// Flat WorkItem response projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class WorkItemResponseModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public WorkItemStatus Status { get; set; }
    public WorkItemPriority Priority { get; set; }
    public DateTime? DueAt { get; set; }
    public string? OwnerEntityTypeKey { get; set; }
    public Guid? OwnerEntityId { get; set; }
    public Guid? AssignedToId { get; set; }
    public DateTime? CompletedAt { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}
