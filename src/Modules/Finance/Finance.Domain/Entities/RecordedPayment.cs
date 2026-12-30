using Core.Domain.Abstractions;
using Core.Domain.Enums;

namespace Finance.Domain.Entities;

/// <summary>
/// Manual/external payment fact. This records money reported by an operator; it is not a card
/// processor transaction and does not imply provider settlement.
/// </summary>
public class RecordedPayment : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string PaymentNumber { get; set; } = null!;
    public PaymentStatus Status { get; set; } = PaymentStatus.Recorded;
    public PaymentMethod Method { get; set; }

    public string CurrencyCode { get; set; } = null!;
    public decimal Amount { get; set; }
    public decimal AllocatedAmount { get; set; }

    /// <summary>
    /// Explicit optimistic-concurrency token for allocation. Allocation changes this value with
    /// <see cref="AllocatedAmount"/> so the available balance is never consumed twice.
    /// </summary>
    public long Version { get; set; } = 1;

    public Guid PayerContactId { get; set; }
    public Guid? ReservationId { get; set; }
    public Guid? SchedulableResourceId { get; set; }
    public Guid? FacilityResourceProfileId { get; set; }

    public OperationalScopeLevel ScopeLevel { get; set; } = OperationalScopeLevel.Tenant;
    public Guid? BranchId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? SourceEntityTypeKey { get; set; }
    public Guid? SourceEntityId { get; set; }

    public DateTime RecordedAtUtc { get; set; }
    public Guid RecordedByActorId { get; set; }

    public string IdempotencyKey { get; set; } = null!;
    public string? ExternalReference { get; set; }
    public string? Reason { get; set; }

    public decimal UnallocatedAmount => Math.Max(Amount - AllocatedAmount, 0m);
}
