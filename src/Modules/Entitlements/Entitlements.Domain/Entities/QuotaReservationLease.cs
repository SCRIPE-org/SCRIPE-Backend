using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Durable TTL-bounded batch quota reservation lease (used by DataTransfer async jobs)
/// so concurrent bulk imports cannot exceed tenant limits and crashed jobs auto-release slots.
/// </summary>
public class QuotaReservationLease : AuditableEntity<Guid>, ITenantAwareEntity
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
                _tenantId = value;
        }
    }

    public string ResourceType { get; set; } = null!;
    public int ReservedCount { get; set; }
    public int ConfirmedCount { get; set; }
    public string CorrelationKey { get; set; } = null!;
    public string Status { get; set; } = "Active"; // Active | Reconciled | Expired
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ReconciledAtUtc { get; set; }
}
