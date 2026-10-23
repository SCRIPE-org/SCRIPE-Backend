using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>Tenant-scoped idempotency receipt committed with an atomic Person identity.</summary>
public sealed class PartyPersonCreateReceipt : AuditableEntity<Guid>, ITenantAwareEntity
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
    public Guid PartyId { get; init; }
}
