using Core.Application.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Services;

/// <summary>
/// Field-level security (FLS) projection and redaction helpers for QuestPDF invoice generation.
/// Ensures restricted invoice fields are masked or omitted before PDF document layout executes.
/// </summary>
public static class InvoicePdfRedactionHelper
{
    /// <summary>
    /// Placeholder rendered inside PDF cells when a required display field is restricted.
    /// </summary>
    public const string RedactedPlaceholder = "[REDACTED]";

    private const string ResourceName = "invoices";

    /// <summary>
    /// Resolves restricted field names for the <c>invoices</c> resource.
    /// Returns an empty set when no resolver is supplied.
    /// </summary>
    public static async Task<IReadOnlySet<string>> ResolveRestrictedFieldsAsync(
        IRestrictedFieldsResolver? resolver,
        CancellationToken ct = default
    )
    {
        if (resolver is null)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var fields = await resolver.GetRestrictedFieldsAsync(ResourceName, ct);
        return fields.Count == 0
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Projects an <see cref="Invoice"/> and resolved tenant identity into an immutable
    /// PDF render model with all restricted fields masked or omitted.
    /// </summary>
    public static RedactedInvoicePdfModel BuildModel(
        Invoice invoice,
        string tenantName,
        string tenantDomain,
        IReadOnlySet<string> restricted
    )
    {
        var hideInvoiceNumber = IsAny(restricted, "invoiceNumber");
        var hideTenantName = IsAny(restricted, "tenantName");
        var hideTenantDomain = IsAny(restricted, "tenantDomain", "tenantCode", "tenantId");
        var hideStatus = IsAny(restricted, "status");
        var hideCreatedAt = IsAny(restricted, "createdAt");
        var hideDueDate = IsAny(restricted, "dueDate");
        var hidePaidAt = IsAny(restricted, "paidAt");
        var hideBillingCycle = IsAny(restricted, "billingCycle");
        var hideCurrency = IsAny(restricted, "currency");
        var hideSubTotal = IsAny(restricted, "subTotal");
        var hideDiscount = IsAny(restricted, "discountAmount");
        var hideTax = IsAny(restricted, "taxAmount");
        var hideTotal = IsAny(restricted, "total");
        var hideNotes = IsAny(restricted, "notes");

        var hideLineItems = IsAny(restricted, "lineItems");
        var hideLineDescription = IsAny(restricted, "description", "lineItems.description");
        var hideLineQuantity = IsAny(restricted, "quantity", "lineItems.quantity");
        var hideLineUnitPrice = IsAny(restricted, "unitPrice", "lineItems.unitPrice");
        var hideLineTotal = IsAny(restricted, "total", "lineItems.total");

        var lineItems = new List<RedactedInvoiceLineItem>();
        if (hideLineItems)
        {
            lineItems.Add(
                new RedactedInvoiceLineItem(
                    Index: "1",
                    Description: RedactedPlaceholder,
                    Quantity: RedactedPlaceholder,
                    UnitPrice: RedactedPlaceholder,
                    Total: RedactedPlaceholder
                )
            );
        }
        else if (invoice.LineItems is { Count: > 0 })
        {
            var idx = 1;
            foreach (var item in invoice.LineItems)
            {
                lineItems.Add(
                    new RedactedInvoiceLineItem(
                        Index: idx.ToString(),
                        Description: hideLineDescription ? RedactedPlaceholder : item.Description,
                        Quantity: hideLineQuantity ? RedactedPlaceholder : item.Quantity.ToString(),
                        UnitPrice: hideLineUnitPrice ? RedactedPlaceholder : $"{item.UnitPrice:N2}",
                        Total: hideLineTotal ? RedactedPlaceholder : $"{item.Total:N2}"
                    )
                );
                idx++;
            }
        }
        else
        {
            var fallbackAmount = hideTotal ? RedactedPlaceholder : $"{invoice.Total:N2}";
            lineItems.Add(
                new RedactedInvoiceLineItem(
                    Index: "1",
                    Description: hideLineDescription ? RedactedPlaceholder : "Subscription",
                    Quantity: hideLineQuantity ? RedactedPlaceholder : "1",
                    UnitPrice: hideLineUnitPrice ? RedactedPlaceholder : fallbackAmount,
                    Total: hideLineTotal ? RedactedPlaceholder : fallbackAmount
                )
            );
        }

        var statusText = hideStatus ? RedactedPlaceholder : invoice.Status.ToString();
        var showPaidBanner = !hideStatus && invoice.Status == InvoiceStatus.Paid;
        var paidConfirmationText = hidePaidAt
            ? "Payment confirmed. Thank you for your business."
            : $"Paid on {invoice.PaidAt:MMM dd, yyyy}. Thank you for your business.";

        return new RedactedInvoicePdfModel(
            InvoiceNumber: hideInvoiceNumber ? RedactedPlaceholder : invoice.InvoiceNumber,
            TenantName: hideTenantName ? RedactedPlaceholder : tenantName,
            TenantDomain: hideTenantDomain ? string.Empty : tenantDomain,
            Status: statusText,
            CreatedAtDisplay: hideCreatedAt
                ? RedactedPlaceholder
                : $"{invoice.CreatedAt:MMM dd, yyyy}",
            DueDateDisplay: hideDueDate
                ? RedactedPlaceholder
                : $"{invoice.DueDate:MMM dd, yyyy}",
            PaidAtDisplay: hidePaidAt || !invoice.PaidAt.HasValue
                ? null
                : $"{invoice.PaidAt.Value:MMM dd, yyyy}",
            BillingCycle: hideBillingCycle ? RedactedPlaceholder : invoice.BillingCycle.ToString(),
            Currency: hideCurrency ? RedactedPlaceholder : invoice.Currency.ToString(),
            SubTotalDisplay: hideSubTotal ? RedactedPlaceholder : $"{invoice.SubTotal:N2}",
            ShowDiscount: !hideDiscount && invoice.DiscountAmount > 0,
            DiscountDisplay: $"-{invoice.DiscountAmount:N2}",
            ShowTax: !hideTax && invoice.TaxAmount > 0,
            TaxDisplay: $"{invoice.TaxAmount:N2}",
            TotalDisplay: hideTotal ? RedactedPlaceholder : $"{invoice.Total:N2}",
            Notes: hideNotes || string.IsNullOrWhiteSpace(invoice.Notes) ? null : invoice.Notes,
            ShowPaidBanner: showPaidBanner,
            PaidConfirmationText: paidConfirmationText,
            LineItems: lineItems
        );
    }

    private static bool IsAny(IReadOnlySet<string> restricted, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (restricted.Contains(key))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Redacted invoice model passed into QuestPDF layout builders.
    /// </summary>
    public sealed record RedactedInvoicePdfModel(
        string InvoiceNumber,
        string TenantName,
        string TenantDomain,
        string Status,
        string CreatedAtDisplay,
        string DueDateDisplay,
        string? PaidAtDisplay,
        string BillingCycle,
        string Currency,
        string SubTotalDisplay,
        bool ShowDiscount,
        string DiscountDisplay,
        bool ShowTax,
        string TaxDisplay,
        string TotalDisplay,
        string? Notes,
        bool ShowPaidBanner,
        string PaidConfirmationText,
        IReadOnlyList<RedactedInvoiceLineItem> LineItems
    );

    /// <summary>
    /// Redacted single line item rendered in an invoice PDF table.
    /// </summary>
    public sealed record RedactedInvoiceLineItem(
        string Index,
        string Description,
        string Quantity,
        string UnitPrice,
        string Total
    );
}
