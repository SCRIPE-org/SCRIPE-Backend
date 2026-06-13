
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Queries.Leads.GetLeadActivity;

/// <summary>
/// Single activity event in the lead's timeline.
/// </summary>
public sealed record LeadActivityResponse(
    string Id,
    LeadActivityType Type,
    string Summary,
    string? Note,
    LeadStatus? FromStatus,
    LeadStatus? ToStatus,
    string? ActorAdminId,
    string? ActorName,
    DateTime OccurredAt
);
