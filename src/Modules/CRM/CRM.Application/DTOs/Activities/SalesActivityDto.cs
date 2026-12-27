using AstraFlow.Security;
using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Activities;

/// <summary>
/// Wire representation of a commercial sales activity on the CRM timeline.
/// Matches §9.1 EP-ACTIVITIES-LIST normative wire shape.
/// </summary>
public sealed record SalesActivityDto(
    string ActivityId,
    string? LeadId,
    string? AccountId,
    string? OpportunityId,
    string? CanonicalContactId,
    SalesActivityKind ActivityKind,
    string Summary,
    [property: AstraSensitive] string? BodyText,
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
