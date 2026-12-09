using Core.Domain.Abstractions;
using Core.Domain.Enums;

namespace Finance.Domain.Entities;

/// <summary>
/// Represents the CustomerInvoiceLine type.
/// </summary>
public class CustomerInvoiceLine : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid InvoiceId { get; set; }
    public string Description { get; set; } = null!;
    public InvoiceLineType LineType { get; set; } = InvoiceLineType.Charge;

    public decimal Quantity { get; set; } = 1m;
    public decimal UnitAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }

    public int SortOrder { get; set; }
    public Guid? PriceSnapshotLineId { get; set; }

    public OperationalScopeLevel ScopeLevel { get; set; } = OperationalScopeLevel.Tenant;
    public Guid? BranchId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? FacilityResourceProfileId { get; set; }
    public string? SourceEntityTypeKey { get; set; }
    public Guid? SourceEntityId { get; set; }

    public decimal AllocatedAmount { get; set; }
    public decimal RefundedAmount { get; set; }

    public decimal NetSettledAmount => Math.Max(AllocatedAmount - RefundedAmount, 0m);
    public decimal OutstandingAmount => Math.Max(TotalAmount - NetSettledAmount, 0m);
}
