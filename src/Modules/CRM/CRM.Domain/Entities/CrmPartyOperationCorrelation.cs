using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Correlation audit linking CRM domain transactions to PartyKernel aggregate records.
/// Enforces cross-module traceability without physical foreign key constraints (D5/B).
/// </summary>
public class CrmPartyOperationCorrelation : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant data isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// CRM entity classification (e.g. "crm.lead", "crm.account", "crm.opportunity").
    /// </summary>
    public string CrmEntityType { get; set; } = null!;

    /// <summary>
    /// Primary key identifier of the correlated CRM entity.
    /// </summary>
    public Guid CrmEntityId { get; set; }

    /// <summary>
    /// Logical identifier of the canonical PartyKernel party entity.
    /// </summary>
    public Guid PartyId { get; set; }

    /// <summary>
    /// Relationship semantic kind (e.g. "AccountOrganization", "ContactPerson", "OpportunityPartyGate").
    /// </summary>
    public string CorrelationKind { get; set; } = null!;

    /// <summary>
    /// UTC timestamp when this correlation link was established.
    /// </summary>
    public DateTime CorrelatedAtUtc { get; set; }
}
