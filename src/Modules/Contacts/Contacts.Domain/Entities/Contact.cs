using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Contacts.Domain.Entities;

/// <summary>
/// Contact entity
/// </summary>
public class Contact : AuditableEntity<Guid>, ITenantAwareEntity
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
            // infrastructure that stamps an unowned row, but never transfer an owned Contact.
            if (!_tenantId.HasValue)
            {
                _tenantId = value;
            }
        }
    }

    public ContactType Type { get; init; }

    [AuditRedacted]
    public string DisplayName { get; set; } = null!;
    public Guid? LinkedUserId { get; set; }
    public Guid? LinkedCustomerAccountId { get; set; }

    /// <summary>
    /// Application-managed optimistic concurrency token for the Contact identity aggregate.
    /// Nullable only to support additive deployment over existing rows; new Contacts always
    /// receive a token and the first successful update upgrades legacy null-token rows.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
