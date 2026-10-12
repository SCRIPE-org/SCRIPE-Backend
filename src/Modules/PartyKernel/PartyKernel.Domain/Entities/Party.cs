using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace PartyKernel.Domain.Entities;

/// <summary>
/// Party entity
/// </summary>
public class Party : AuditableEntity<Guid>, ITenantAwareEntity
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
            // The base persistence contract requires a setter. Allow initial assignment for
            // infrastructure that stamps an unowned row, but never transfer an owned Party.
            if (!_tenantId.HasValue)
            {
                _tenantId = value;
            }
        }
    }

    public PartyType Type { get; init; }
    [AuditRedacted]
    public string DisplayName { get; set; } =
    null!;
    public Guid? LinkedAdminId { get; set; }
    public Guid? LinkedUserId { get; set; }
}
