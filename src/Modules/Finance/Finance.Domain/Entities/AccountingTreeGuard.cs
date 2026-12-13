using Core.Domain.Abstractions;

namespace Finance.Domain.Entities;

/// <summary>Optimistic serialization point for account hierarchy mutations in one legal entity.</summary>
public sealed class AccountingTreeGuard : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid LegalEntityId { get; set; }
    public long Version { get; set; } = 1;
}
