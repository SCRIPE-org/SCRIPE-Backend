using WorkManagement.Domain.Enums;

namespace WorkManagement.Application.DTOs;

/// <summary>
/// Response DTO for a work item in list results (GET list).
/// </summary>
public sealed record WorkItemListResponse(
    string Id,
    string Title,
    WorkItemStatus Status,
    WorkItemPriority Priority,
    DateTime? DueAt,
    string? OwnerEntityTypeKey,
    Guid? AssignedToId,
    bool IsActive,
    DateTime CreatedAt
);
