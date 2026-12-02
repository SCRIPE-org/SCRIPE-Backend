using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Activities;

/// <summary>
/// Response payload returned after creating a follow-up work item linked to a CRM sales activity.
/// </summary>
public sealed record FollowUpCreatedResponseDto(
    string WorkItemRefId,
    string WorkItemStatus,
    SalesActivityDto FollowUpActivity,
    bool IsReplay = false
);
