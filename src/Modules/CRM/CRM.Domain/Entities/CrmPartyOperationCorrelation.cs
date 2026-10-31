using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Correlation audit linking CRM domain transactions to PartyKernel aggregate records.
/// </summary>
public class CrmPartyOperationCorrelation : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string CrmEntityType { get; set; } = null!;
    public Guid CrmEntityId { get; set; }
    public Guid PartyId { get; set; }
    public string CorrelationKind { get; set; } = null!;
    public DateTime CorrelatedAtUtc { get; set; }
}
