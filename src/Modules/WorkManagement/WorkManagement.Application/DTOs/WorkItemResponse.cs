using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.DTOs;

/// <summary>
/// Response DTO for a work item (GET by ID).
/// </summary>
public sealed record WorkItemResponse(
    string Id,
    string Title,
    string? Description,
    WorkItemStatus Status,
    WorkItemPriority Priority,
    DateTime? DueAt,
    string? OwnerEntityTypeKey,
    Guid? OwnerEntityId,
    Guid? AssignedToId,
    DateTime? CompletedAt,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
