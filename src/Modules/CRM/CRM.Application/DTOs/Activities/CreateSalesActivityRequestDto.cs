using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Activities;

/// <summary>
/// Request payload for logging a new append-only CRM sales activity.
/// </summary>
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
