namespace CRM.Application.Mapping;

/// <summary>
/// Flat Activity domain model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public class CrmActivityModel
{
    public string ActivityId { get; set; } = string.Empty;
    public string? LeadId { get; set; }
    public string? AccountId { get; set; }
    public string? OpportunityId { get; set; }
    public string? CanonicalContactId { get; set; }
    public string ActivityKind { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string? BodyText { get; set; }
    public string? WorkItemRefId { get; set; }
    public string? WorkItemStatus { get; set; }
    public string? CommunicationRefId { get; set; }
    public string? CommunicationDeliveryStatus { get; set; }
    public string? ActorUserId { get; set; }
    public string ActorDisplaySnapshot { get; set; } = string.Empty;
}
