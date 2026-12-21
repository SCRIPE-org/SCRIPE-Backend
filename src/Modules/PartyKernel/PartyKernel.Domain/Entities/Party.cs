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
    public string DisplayName { get; set; } = null!;
    public Guid? LinkedAdminId { get; set; }
    public Guid? LinkedCustomerAccountId { get; set; }

    /// <summary>
    /// Application-managed optimistic concurrency token for the Party identity aggregate.
    /// Nullable only to support additive deployment over existing rows; new Parties always
    /// receive a token and the first successful update upgrades legacy null-token rows.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
