using Core.Domain.Abstractions;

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
}

