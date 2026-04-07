using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Platform invoice generated for tenant subscriptions.
/// Supports both Stripe-hosted invoices and server-generated branded PDFs.
///
/// Billing details are snapshot at invoice time for legal compliance.
/// </summary>
public class Invoice : AuditableEntity<Guid>
{
    /// <summary>Tenant this invoice belongs to.</summary>
    public Guid TenantId { get; set; }

    /// <summary>Subscription that generated this invoice.</summary>
    public Guid? SubscriptionId { get; set; }

    /// <summary>Sequential invoice number per tenant: INV-{YEAR}-{SEQ}.</summary>
    [MaxLength(50)]
    public string InvoiceNumber { get; set; } = string.Empty;

    /// <summary>Current invoice status.</summary>
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;

    /// <summary>Whether this is a platform or user-subscription invoice.</summary>
    public InvoiceSource Source { get; set; } = InvoiceSource.Platform;

    /// <summary>Date the invoice was issued.</summary>
    public DateTime InvoiceDate { get; set; }

    /// <summary>Alias for InvoiceDate to support billing workflows.</summary>
    public DateTime IssueDate
    {
        get => InvoiceDate;
        set => InvoiceDate = value;
    }

    /// <summary>Payment due date (null = due on receipt).</summary>
    public DateTime? DueDate { get; set; }

    /// <summary>Invoice scope — maps to Source for billing workflow compatibility.</summary>
    public InvoiceScope Scope
    {
        get => Source switch
        {
            InvoiceSource.Platform => InvoiceScope.Platform,
            InvoiceSource.UserSubscription => InvoiceScope.Tenant,
            _ => InvoiceScope.Platform,
        };
        set => Source = value switch
        {
            InvoiceScope.Tenant => InvoiceSource.UserSubscription,
            _ => InvoiceSource.Platform,
        };
    }

    // ── Amounts ──

    /// <summary>Subtotal before tax and discounts.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal Subtotal { get; set; }

    /// <summary>Tax amount.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TaxAmount { get; set; }

    /// <summary>Discount amount applied.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountAmount { get; set; }

    /// <summary>Final total = Subtotal + Tax - Discount.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    /// <summary>Platform fee (for Stripe Connect invoices).</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? PlatformFee { get; set; }

    /// <summary>Amount actually paid.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? PaidAmount { get; set; }

    /// <summary>When payment was received.</summary>
    public DateTime? PaidAt { get; set; }

    /// <summary>Invoice currency.</summary>
    public Currency Currency { get; set; }

    // ── Stripe Sync ──

    /// <summary>Stripe Invoice ID.</summary>
    [MaxLength(100)]
    public string? StripeInvoiceId { get; set; }

    /// <summary>Stripe Payment Intent ID for this invoice's payment.</summary>
    [MaxLength(100)]
    public string? StripePaymentIntentId { get; set; }

    /// <summary>URL to Stripe's hosted invoice page.</summary>
    [MaxLength(2000)]
    public string? StripeHostedUrl { get; set; }

    /// <summary>Alias for StripeHostedUrl.</summary>
    public string? StripeInvoiceUrl
    {
        get => StripeHostedUrl;
        set => StripeHostedUrl = value;
    }

    /// <summary>URL to Stripe's auto-generated PDF.</summary>
    [MaxLength(2000)]
    public string? StripePdfUrl { get; set; }

    /// <summary>Alias for StripePdfUrl.</summary>
    public string? StripeInvoicePdf
    {
        get => StripePdfUrl;
        set => StripePdfUrl = value;
    }

    // ── Branded PDF ──

    /// <summary>Local file path for the server-generated branded PDF.</summary>
    [MaxLength(500)]
    public string? BrandedPdfPath { get; set; }

    // ── Billing Details (snapshot at invoice time) ──

    /// <summary>Company name at time of invoicing.</summary>
    [MaxLength(300)]
    public string? CompanyName { get; set; }

    /// <summary>Company address at time of invoicing.</summary>
    [MaxLength(500)]
    public string? CompanyAddress { get; set; }

    /// <summary>VAT ID at time of invoicing.</summary>
    [MaxLength(100)]
    public string? VatId { get; set; }

    /// <summary>Tax registration number at time of invoicing.</summary>
    [MaxLength(100)]
    public string? TaxRegistrationNumber { get; set; }

    /// <summary>Optional notes / memo.</summary>
    [MaxLength(2000)]
    public new string? Notes { get; set; }

    // ── Navigation ──

    public virtual TenantSubscription? Subscription { get; set; }
    public virtual ICollection<InvoiceLineItem> LineItems { get; set; } = new List<InvoiceLineItem>();
}

/// <summary>
/// Individual line item on an invoice.
/// </summary>
public class InvoiceLineItem : Entity<Guid>
{
    /// <summary>Parent invoice.</summary>
    public Guid InvoiceId { get; set; }

    /// <summary>Line item description (e.g., "Enterprise Edition - Monthly").</summary>
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    /// <summary>Quantity (usually 1 for subscriptions).</summary>
    public int Quantity { get; set; } = 1;

    /// <summary>Price per unit.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    /// <summary>Total = Quantity * UnitPrice.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalPrice { get; set; }

    /// <summary>Tax rate percentage applied to this line item.</summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal TaxRate { get; set; }

    /// <summary>Tax amount for this line item.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal TaxAmount { get; set; }

    /// <summary>Tax code from Stripe Tax (e.g., "txcd_10000000").</summary>
    [MaxLength(50)]
    public string? TaxCode { get; set; }

    /// <summary>Alias for TotalPrice.</summary>
    public decimal LineTotal
    {
        get => TotalPrice;
        set => TotalPrice = value;
    }

    /// <summary>Edition name (for platform invoices).</summary>
    [MaxLength(200)]
    public string? EditionName { get; set; }

    /// <summary>Plan name (for tenant invoices).</summary>
    [MaxLength(200)]
    public string? PlanName { get; set; }

    // ── Navigation ──
    public virtual Invoice Invoice { get; set; } = null!;
}

/// <summary>Invoice lifecycle status.</summary>
public enum InvoiceStatus
{
    /// <summary>Invoice created, not yet finalized.</summary>
    Draft = 0,

    /// <summary>Invoice finalized and ready for payment.</summary>
    Finalized = 1,

    /// <summary>Invoice sent to tenant.</summary>
    Sent = 2,

    /// <summary>Invoice paid in full.</summary>
    Paid = 3,

    /// <summary>Invoice voided (no longer valid).</summary>
    Void = 4,

    /// <summary>Invoice refunded.</summary>
    Refunded = 5,

    /// <summary>Invoice is past due date.</summary>
    Overdue = 6,

    /// <summary>Invoice marked as uncollectible.</summary>
    Uncollectible = 7,
}

/// <summary>Source of the invoice.</summary>
public enum InvoiceSource
{
    /// <summary>Platform billing (Edition subscription).</summary>
    Platform = 0,

    /// <summary>User subscription (Tenant Plan).</summary>
    UserSubscription = 1,
}

/// <summary>Invoice scope for billing workflow queries.</summary>
public enum InvoiceScope
{
    /// <summary>Platform-level billing.</summary>
    Platform = 0,

    /// <summary>Tenant-level billing (end-user plans).</summary>
    Tenant = 1,
}
