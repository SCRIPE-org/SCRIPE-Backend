using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>
/// OrganizationProfile entity
/// </summary>
public class OrganizationProfile : AuditableEntity<Guid>, ITenantAwareEntity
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

    public Guid ContactId { get; init; }
    public virtual Contact ContactNavigation { get; set; } = null!;

    [AuditRedacted]
    public string LegalName { get; set; } = null!;

    [AuditRedacted]
    public string? TaxId { get; set; }
}
