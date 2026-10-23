using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
/// PartyOrganization entity
/// </summary>
public class PartyOrganization : AuditableEntity<Guid>, ITenantAwareEntity
{
    private Guid? _tenantId;

    public Guid? TenantId
    {
        get => _tenantId;
        init => _tenantId = value;
    }

    Guid? ITenantAwareEntity.TenantId
    {
        get => TenantId;
        set
        {
            if (!_tenantId.HasValue)
            {
                _tenantId = value;
            }
        }
    }

    public Guid PartyId { get; init; }
    public virtual Party PartyNavigation { get; set; } = null!;
    [AuditRedacted]
    public string LegalName { get; set; } =
    null!;
    [AuditRedacted]
    public string? TaxId { get; set; }
}
