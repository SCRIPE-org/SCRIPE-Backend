using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>
/// Concurrency-safe count of active Contact roots for one tenant. Initialized from Contact rows on first
/// use, then changed in the same database save as the corresponding create or soft delete.
/// </summary>
public sealed class ContactTenantUsage : AuditableEntity<Guid>, ITenantAwareEntity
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

    public int Used { get; private set; }
    public int Revision { get; private set; }

    public static ContactTenantUsage Initialize(Guid tenantId, int activeContactCount) =>
        new()
        {
            Id = tenantId,
            TenantId = tenantId,
            Used = activeContactCount,
        };

    public bool TryReserve(int maximum)
    {
        if (maximum >= 0 && Used >= maximum)
        {
            return false;
        }

        Used = checked(Used + 1);
        Revision = checked(Revision + 1);
        return true;
    }

    public void Release()
    {
        if (Used == 0)
        {
            return;
        }

        Used--;
        Revision = checked(Revision + 1);
    }
}
