using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>Serializes schedule authoring per tenant using one portable database compare-and-swap.</summary>
public sealed class TrainingSessionSchedulingFence : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public long Revision { get; set; }
}
