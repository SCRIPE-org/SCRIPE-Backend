namespace WorkManagement.Application.Mapping;

/// <summary>
/// Flat WorkItem domain model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public class WorkItemModel
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = "Todo";
    public string Priority { get; set; } = "Normal";
    public string? OwnerEntityTypeKey { get; set; }
    public string? OwnerEntityId { get; set; }
    public string? AssignedToId { get; set; }
    public bool IsActive { get; set; } = true;
    public string CreatedAtUtc { get; set; } = string.Empty;
}
