using CRM.Domain.Enums;

namespace CRM.Application.Activities.DTOs;

/// <summary>
/// Wire representation of a commercial sales activity on the CRM timeline.
/// Matches §9.1 EP-ACTIVITIES-LIST normative wire shape.
/// </summary>
public sealed record SalesActivityDto(
    string ActivityId,
    string? LeadId,
    string? AccountId,
    string? OpportunityId,
    string? PartyId,
    SalesActivityKind ActivityKind,
    string Summary,
    string? BodyText,
    string? WorkItemRefId,
    string? WorkItemStatus,
    string? CommunicationRefId,
    string? CommunicationDeliveryStatus,
    string? ActorUserId,
    string ActorDisplaySnapshot,
    DateTime OccurredAtUtc,
    IReadOnlyList<string> MaskedFieldKeys,
    bool IsReplay = false
);

public sealed record CreateSalesActivityRequestDto(
    string ActivityKind,
    string Summary,
    string? BodyText = null,
    string? LeadId = null,
    string? AccountId = null,
    string? OpportunityId = null,
    bool ContainsPii = false,
    DateTime? OccurredAtUtc = null
);

public sealed record CreateActivityFollowUpRequestDto(
    string Title,
    string? Description = null,
    string AssigneeUserId = null!,
    DateTime? DueAtUtc = null
);

public sealed record FollowUpCreatedResponseDto(
    string WorkItemRefId,
    string WorkItemStatus,
    SalesActivityDto FollowUpActivity,
    bool IsReplay = false
);
