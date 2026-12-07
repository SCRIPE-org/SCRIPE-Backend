using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Individual line item on an invoice.
/// Typically one per subscription cycle (e.g., "Professional Edition - Monthly").
/// </summary>
public class InvoiceLineItem : AuditableEntity<Guid>
{
    /// <summary>The invoice this line item belongs to.</summary>
    public Guid InvoiceId { get; set; }

    /// <summary>Denormalized tenant identifier (mirrors parent <see cref="Invoice.TenantId"/>) for direct Row-Level Security enforcement.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Description of the line item (e.g., "Professional Edition - Monthly").</summary>
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Number of units (usually 1 for subscription billing).</summary>
    public int Quantity { get; set; } = 1;

    /// <summary>Price per unit in the invoice currency.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    /// <summary>Line item total = Quantity × UnitPrice.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Total { get; set; }

    // ── Navigation ──

    /// <summary>The parent invoice.</summary>
    public virtual Invoice Invoice { get; set; } = null!;
}
