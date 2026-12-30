using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>Tenant-scoped idempotency receipt for a typed Organization create request.</summary>
public sealed class OrganizationProfileCreateReceipt : AuditableEntity<Guid>, ITenantAwareEntity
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

    public string KeyHash { get; init; } = null!;
    public string RequestHash { get; init; } = null!;
    public Guid ContactId { get; init; }
}
