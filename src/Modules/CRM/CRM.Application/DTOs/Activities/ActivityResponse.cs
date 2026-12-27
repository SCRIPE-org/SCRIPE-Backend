using AstraFlow.Security;

namespace CRM.Application.DTOs.Activities;

/// <summary>
/// Detailed API response for CRM Sales Activity queries generated via AstraFlow compile-time mapping.
/// Decorated with [AstraSensitive] for FLS governance.
/// </summary>
public class ActivityResponse
{
    public string ActivityId { get; set; } = string.Empty;
    public string? LeadId { get; set; }
    public string? AccountId { get; set; }
    public string? OpportunityId { get; set; }
    public string? CanonicalContactId { get; set; }
    public string ActivityKind { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;

    [AstraSensitive]
    public string? BodyText { get; set; }

    public string? WorkItemRefId { get; set; }
    public string? WorkItemStatus { get; set; }
    public string? CommunicationRefId { get; set; }
    public string? CommunicationDeliveryStatus { get; set; }
    public string? ActorUserId { get; set; }
    public string ActorDisplaySnapshot { get; set; } = string.Empty;
}
