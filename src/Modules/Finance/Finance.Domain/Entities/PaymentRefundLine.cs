using Core.Domain.Abstractions;
using Core.Domain.Enums;

namespace Finance.Domain.Entities;

/// <summary>
/// Line-level attribution of a <see cref="PaymentRefund"/> to a specific
/// <see cref="CustomerInvoiceLine"/> so consolidated cross-branch invoices enforce line-level
/// operational scope during refunds.
/// </summary>
public class PaymentRefundLine : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid PaymentRefundId { get; set; }
    public Guid CustomerInvoiceLineId { get; set; }
    public decimal Amount { get; set; }

    public OperationalScopeLevel ScopeLevel { get; set; } = OperationalScopeLevel.Tenant;
    public Guid? BranchId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? FacilityResourceProfileId { get; set; }
}
