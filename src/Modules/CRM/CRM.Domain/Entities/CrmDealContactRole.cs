using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Buying Committee Contact Role linking a Contact (`PartyKernel` Person) to a <see cref="CrmOpportunity"/> (`SCRIPE-765`).
/// </summary>
public class CrmDealContactRole : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Linked commercial opportunity identifier.
    /// </summary>
    public Guid OpportunityId { get; set; }

    /// <summary>
    /// Linked Contact Party ID from PartyKernel.
    /// </summary>
    public Guid ContactPartyId { get; set; }

    /// <summary>
    /// Stakeholder role in the buying committee (`DecisionMaker`, `Champion`, `Legal`, `Finance`, `Technical`).
    /// </summary>
    public string StakeholderRole { get; set; } = "DecisionMaker";

    /// <summary>
    /// Indicates whether this contact is the primary point of contact for the opportunity.
    /// </summary>
    public bool IsPrimary { get; set; }
}
