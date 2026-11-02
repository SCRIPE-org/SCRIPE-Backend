using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// Append-only commercial sales activity (notes, call logs, meeting notes, lifecycle events).
/// Follows D5/B architecture: CRM owns activity timeline; WorkManagement owns follow-up tasks.
/// </summary>
public class CrmSalesActivity : Entity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid? LeadId { get; set; }
    public Guid? AccountId { get; set; }
    public Guid? OpportunityId { get; set; }
    public Guid? PartyId { get; set; }

    public SalesActivityKind ActivityKind { get; set; }
    public string Summary { get; set; } = null!;
    public string? BodyText { get; set; }
    public string? MetadataJson { get; set; }

    public Guid? WorkItemRefId { get; set; }
    public Guid? CommunicationRefId { get; set; }
    public bool ContainsPii { get; set; }

    public Guid? ActorUserId { get; set; }
    public string ActorDisplaySnapshot { get; set; } = null!;
    public DateTime OccurredAtUtc { get; set; }

    // Navigation properties for EF within CRM module
    public CrmLead? Lead { get; set; }
    public CrmAccountPartyRef? Account { get; set; }
    public CrmOpportunity? Opportunity { get; set; }
}
