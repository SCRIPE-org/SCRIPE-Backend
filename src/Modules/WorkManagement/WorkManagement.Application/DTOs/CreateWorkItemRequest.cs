using System.ComponentModel.DataAnnotations;
using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.DTOs;

/// <summary>
/// Request DTO for creating a work item (task).
/// </summary>
public sealed record CreateWorkItemRequest(
    [Required] [MaxLength(200)] string Title,
    [MaxLength(2000)] string? Description,
    WorkItemStatus Status,
    WorkItemPriority Priority,
    DateTime? DueAt,
    [MaxLength(100)] string? OwnerEntityTypeKey,
    Guid? OwnerEntityId,
    Guid? AssignedToId
);
