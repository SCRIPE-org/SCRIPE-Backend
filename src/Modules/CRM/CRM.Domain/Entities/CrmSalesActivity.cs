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
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Optional linked Lead ID.
    /// </summary>
    public Guid? LeadId { get; set; }

    /// <summary>
    /// Optional linked Account ID.
    /// </summary>
    public Guid? AccountId { get; set; }

    /// <summary>
    /// Optional linked Opportunity ID.
    /// </summary>
    public Guid? OpportunityId { get; set; }

    /// <summary>
    /// Optional verified Contact ID.
    /// </summary>
    public Guid? CanonicalContactId { get; set; }

    /// <summary>
    /// Type of sales activity (Note, Call, Meeting, Task, Email, StageChange).
    /// </summary>
    public SalesActivityKind ActivityKind { get; set; }

    /// <summary>
    /// Headline summary of interaction.
    /// </summary>
    public string Summary { get; set; } = null!;

    /// <summary>
    /// Detailed notes or meeting minutes.
    /// </summary>
    [AuditRedacted]
    public string? BodyText { get; set; }

    /// <summary>
    /// Structured JSON metadata (e.g. call duration, attendees, transition details).
    /// </summary>
    public string? MetadataJson { get; set; }

    /// <summary>
    /// Logical reference to WorkManagement task if follow-up was delegated.
    /// </summary>
    public Guid? WorkItemRefId { get; set; }

    /// <summary>
    /// Logical reference to external communication record if linked.
    /// </summary>
    public Guid? CommunicationRefId { get; set; }

    /// <summary>
    /// Flag indicating whether note body contains protected personal data.
    /// </summary>
    public bool ContainsPii { get; set; }

    /// <summary>
    /// User ID of the sales representative who logged the activity.
    /// </summary>
    public Guid? ActorUserId { get; set; }

    /// <summary>
    /// Display name of actor snapshot at time of logging.
    /// </summary>
    public string ActorDisplaySnapshot { get; set; } = null!;

    /// <summary>
    /// UTC timestamp when activity took place.
    /// </summary>
    public DateTime OccurredAtUtc { get; set; }

    /// <summary>
    /// EF Core navigation property to associated Lead.
    /// </summary>
    public virtual CrmLead? Lead { get; set; }

    /// <summary>
    /// EF Core navigation property to associated Account.
    /// </summary>
    public virtual CrmAccountContactRef? Account { get; set; }

    /// <summary>
    /// EF Core navigation property to associated Opportunity.
    /// </summary>
    public virtual CrmOpportunity? Opportunity { get; set; }
}
