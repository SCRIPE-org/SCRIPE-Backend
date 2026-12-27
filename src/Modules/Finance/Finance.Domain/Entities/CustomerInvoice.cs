using Core.Domain.Abstractions;
using Core.Domain.Enums;

namespace Finance.Domain.Entities;

/// <summary>
/// Finance-owned receivable for a tenant customer. Booking, Contact and Catalog references are scalar
/// ids only; Finance never creates cross-module FKs.
/// </summary>
public class CustomerInvoice : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string InvoiceNumber { get; set; } = null!;
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Issued;

    public Guid CustomerContactId { get; set; }
    public Guid PayerContactId { get; set; }

    public Guid? ReservationId { get; set; }
    public Guid? PriceSnapshotId { get; set; }
    public Guid? SchedulableResourceId { get; set; }
    public Guid? FacilityResourceProfileId { get; set; }

    public OperationalScopeLevel ScopeLevel { get; set; } = OperationalScopeLevel.Tenant;
    public Guid? BranchId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? SourceEntityTypeKey { get; set; }
    public Guid? SourceEntityId { get; set; }

    public string CurrencyCode { get; set; } = null!;

    public decimal SubtotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }

    /// <summary>Signed sum of immutable <see cref="CustomerInvoiceAdjustment"/> facts.</summary>
    public decimal AdjustmentAmount { get; set; }
    public decimal PaidAmount { get; set; }

    /// <summary>
    /// Explicit optimistic-concurrency token for receivable settlement. Allocation changes this
    /// value together with <see cref="PaidAmount"/> so competing allocations cannot silently
    /// over-settle the invoice.
    /// </summary>
    public long Version { get; set; } = 1;

    public DateTime IssuedAtUtc { get; set; }
    public DateTime? DueAtUtc { get; set; }

    public string? Source { get; set; }
    public string? SourceReference { get; set; }

    public decimal EffectiveTotalAmount => Math.Max(TotalAmount + AdjustmentAmount, 0m);
    public decimal OutstandingAmount => Math.Max(EffectiveTotalAmount - PaidAmount, 0m);
    public decimal CreditAmount => Math.Max(PaidAmount - EffectiveTotalAmount, 0m);

    public void RefreshSettlementStatus()
    {
        Status =
            CreditAmount > 0m ? InvoiceStatus.CreditBalance
            : PaidAmount == EffectiveTotalAmount ? InvoiceStatus.Paid
            : PaidAmount > 0m ? InvoiceStatus.PartiallyPaid
            : InvoiceStatus.Issued;
    }
}
