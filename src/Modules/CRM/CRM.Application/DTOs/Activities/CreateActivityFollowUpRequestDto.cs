using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Activities;

/// <summary>
/// Request payload for scheduling a follow-up task linked to a CRM sales activity.
/// </summary>
public sealed record CreateActivityFollowUpRequestDto(
    string Title,
    string? Description = null,
    string AssigneeUserId = null!,
    DateTime? DueAtUtc = null
);
