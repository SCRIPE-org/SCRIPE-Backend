using System.ComponentModel.DataAnnotations;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.DTOs;

/// <summary>
/// Request DTO for updating a work item (task).
/// OwnerEntityTypeKey and OwnerEntityId are set once at create time and are not
/// accepted here (a task does not move between host entities).
/// </summary>
public sealed record UpdateWorkItemRequest(
    [Required] [MaxLength(200)] string Title,
    [MaxLength(2000)] string? Description,
    WorkItemStatus Status,
    WorkItemPriority Priority,
    DateTime? DueAt,
    Guid? AssignedToId,
    bool? IsActive
)
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
