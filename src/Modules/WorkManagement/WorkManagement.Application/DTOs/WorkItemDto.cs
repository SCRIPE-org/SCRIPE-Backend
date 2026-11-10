using AstraFlow.Security;

namespace WorkManagement.Application.DTOs;

/// <summary>
/// Source-generated DTO for WorkItem read models using AstraFlow 2.3.0 compile-time generator.
/// Structured with accessible parameterless constructor and scalar properties per AFM001 invariants.
/// </summary>
public class WorkItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string? OwnerEntityTypeKey { get; set; }
    public string? OwnerEntityId { get; set; }
    public string? AssignedToId { get; set; }
    public bool IsActive { get; set; }
    public string CreatedAtUtc { get; set; } = string.Empty;
}
