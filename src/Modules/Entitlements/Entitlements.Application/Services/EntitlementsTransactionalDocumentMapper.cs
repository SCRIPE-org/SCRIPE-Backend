using System.Globalization;
using Core.Application.Documents;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Services;

/// <summary>
/// Maps Entitlements domain invoices and subscription payment receipts into technology-agnostic
/// <see cref="TransactionalDocumentModel"/> payloads for <see cref="IDocumentGenerationService"/>.
/// Preserves historical frozen numbers, multi-currency amounts, tax/discount breakdowns,
/// Arabic RTL localization, and field-level security (FLS) redactions.
/// </summary>
public static class EntitlementsTransactionalDocumentMapper
{
    /// <summary>
    /// Builds a <see cref="TransactionalDocumentModel"/> for a platform billing <see cref="Invoice"/>
    /// using already-redacted display fields from <see cref="InvoicePdfRedactionHelper"/>.
    /// </summary>
    public static TransactionalDocumentModel BuildInvoiceDocumentModel(
        Invoice invoice,
        InvoicePdfRedactionHelper.RedactedInvoicePdfModel redacted,
        IReadOnlySet<string> restricted,
        string locale,
        bool isWhiteLabel,
        string? tenantCountryCode = null
    )
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(redacted);
        ArgumentNullException.ThrowIfNull(restricted);

        var isRtl = IsArabicLocale(locale);
        var hideInvoiceNumber = IsAny(restricted, "invoiceNumber");
        var hideTenantName = IsAny(restricted, "tenantName");
        var hideStatus = IsAny(restricted, "status");
        var hideDueDate = IsAny(restricted, "dueDate");
        var hidePaidAt = IsAny(restricted, "paidAt");
        var hideBillingCycle = IsAny(restricted, "billingCycle");
        var hideCurrency = IsAny(restricted, "currency");
        var hideSubTotal = IsAny(restricted, "subTotal");
        var hideDiscount = IsAny(restricted, "discountAmount");
        var hideTax = IsAny(restricted, "taxAmount");
        var hideTotal = IsAny(restricted, "total");
        var hideLineItems = IsAny(restricted, "lineItems");
        var hideLineQuantity = IsAny(restricted, "quantity", "lineItems.quantity");
        var hideLineUnitPrice = IsAny(restricted, "unitPrice", "lineItems.unitPrice");
        var hideLineTotal = IsAny(restricted, "total", "lineItems.total");

        var lineItems = BuildInvoiceLineItems(
            invoice,
            redacted,
            hideLineItems,
            hideLineQuantity,
            hideLineUnitPrice,
            hideLineTotal,
            hideTotal,
            isRtl
        );

        var statusLabel = hideStatus
            ? InvoicePdfRedactionHelper.RedactedPlaceholder
            : LocalizeInvoiceStatus(invoice.Status, isRtl);

        var isPaid = !hideStatus && invoice.Status == InvoiceStatus.Paid;
        var isOverdueOrVoid =
            !hideStatus
            && (invoice.Status == InvoiceStatus.Overdue || invoice.Status == InvoiceStatus.Void);

        var issuerName = isWhiteLabel
            ? (
                !hideTenantName && !string.IsNullOrWhiteSpace(redacted.TenantName)
                    ? redacted.TenantName
                    : (isRtl ? "إدارة الفوترة" : "Billing Department")
            )
            : (isRtl ? "محرك الفوترة SCRIPE" : "SCRIPE Billing Engine");

        var issuer = new TransactionalContactBlock(
            Name: issuerName,
            LegalName: SubtitleOrEmpty(isWhiteLabel, isRtl)
        );

        var recipient = new TransactionalContactBlock(
            Name: redacted.TenantName,
            Country: tenantCountryCode,
            ReferenceCode: string.IsNullOrWhiteSpace(redacted.TenantDomain)
                ? null
                : redacted.TenantDomain
        );

        var metadata = new List<KeyValuePair<string, string>>
        {
            new(
                isRtl ? "دورة الفوترة" : "Billing Cycle",
                hideBillingCycle
                    ? InvoicePdfRedactionHelper.RedactedPlaceholder
                    : LocalizeBillingCycle(invoice.BillingCycle.ToString(), isRtl)
            ),
            new(
                isRtl ? "العملة" : "Currency",
                hideCurrency
                    ? InvoicePdfRedactionHelper.RedactedPlaceholder
                    : invoice.Currency.ToString()
            ),
        };

        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(redacted.Notes))
        {
            notes.Add(redacted.Notes);
        }
        if (redacted.ShowPaidBanner)
        {
            var paidNote = isRtl
                ? (
                    hidePaidAt || !invoice.PaidAt.HasValue
                        ? "تم تأكيد السداد. شكراً لتعاملكم معنا."
                        : $"تم السداد بتاريخ {invoice.PaidAt.Value:yyyy-MM-dd}. شكراً لتعاملكم معنا."
                )
                : redacted.PaidConfirmationText;
            notes.Add(paidNote);
        }

        IReadOnlyList<string>? footnotes = null;
        if (hideSubTotal || hideTotal || hideDiscount || hideTax || hideLineItems)
        {
            footnotes =
            [
                isRtl
                    ? "تم حجب بعض الحقول المالية وفقاً لسياسة أمان الحقول."
                    : "Some financial fields have been redacted per field-level security policy.",
            ];
        }

        var currencyCode = hideCurrency
            ? InvoicePdfRedactionHelper.RedactedPlaceholder
            : invoice.Currency.ToString();

        return new TransactionalDocumentModel(
            Kind: TransactionalDocumentKind.Invoice,
            DocumentNumber: redacted.InvoiceNumber,
            Title: isRtl ? "فاتورة" : "Invoice",
            CurrencyCode: currencyCode,
            IssuedAtUtc: invoice.CreatedAt,
            Issuer: issuer,
            Recipient: recipient,
            LineItems: lineItems,
            Subtotal: hideSubTotal ? 0m : invoice.SubTotal,
            Total: hideTotal ? 0m : invoice.Total,
            Subtitle: isRtl ? "فاتورة اشتراك المنصة" : "Platform Subscription Invoice",
            DueAtUtc: hideDueDate ? null : invoice.DueDate,
            PaidAtUtc: hidePaidAt ? null : invoice.PaidAt,
            StatusLabel: statusLabel,
            IsPaidStatus: isPaid,
            IsOverdueOrVoidStatus: isOverdueOrVoid,
            PaymentMethod: isPaid ? (isRtl ? "دفع إلكتروني" : "Online Payment") : null,
            PaymentReference: !hideInvoiceNumber
            && !string.IsNullOrWhiteSpace(invoice.StripePaymentIntentId)
                ? invoice.StripePaymentIntentId
                : null,
            DiscountTotal: hideDiscount ? 0m : invoice.DiscountAmount,
            TaxTotal: hideTax ? 0m : invoice.TaxAmount,
            AmountPaid: isPaid && !hideTotal ? invoice.Total : null,
            BalanceDue: !hideStatus && !hideTotal
                ? (
                    invoice.Status
                        is InvoiceStatus.Paid
                            or InvoiceStatus.Void
                            or InvoiceStatus.Refunded
                        ? 0m
                        : invoice.Total
                )
                : null,
            TaxLabel: isRtl ? "الضريبة" : "Tax",
            MetadataFields: metadata,
            Notes: notes.Count > 0 ? notes : null,
            Footnotes: footnotes
        );
    }

    /// <summary>
    /// Builds a tenant-branded <see cref="TransactionalDocumentModel"/> for a Tier 2 end-user
    /// subscription <see cref="TransactionalDocumentKind.PaymentReceipt"/>.
    /// Guarantees zero SCRIPE platform references for non-internal tenants.
    /// </summary>
    public static TransactionalDocumentModel BuildPaymentReceiptModel(
        string receiptNumber,
        DateTime paymentDateUtc,
        string userName,
        string userEmail,
        string issuerBrandName,
        string? tenantCode,
        string? tenantCountryCode,
        string planName,
        string billingCycleDisplay,
        decimal amountPaid,
        string currencyCode,
        string? nextRenewalDateDisplay,
        string? paymentIntentId,
        string locale,
        bool isInternalTenant = false
    )
    {
        var isRtl = IsArabicLocale(locale);
        var normalizedCurrency = string.IsNullOrWhiteSpace(currencyCode)
            ? "USD"
            : currencyCode.Trim().ToUpperInvariant();

        var safeIssuerName = SanitizeTenantIssuerName(issuerBrandName, isInternalTenant, isRtl);

        var metadata = new List<KeyValuePair<string, string>>
        {
            new(isRtl ? "دورة الفوترة" : "Billing Cycle", billingCycleDisplay),
        };
        if (!string.IsNullOrWhiteSpace(nextRenewalDateDisplay))
        {
            metadata.Add(new(isRtl ? "التجديد القادم" : "Next Renewal", nextRenewalDateDisplay));
        }

        var notes = new List<string>
        {
            isRtl
                ? $"تم سداد المبلغ بنجاح بتاريخ {paymentDateUtc:yyyy-MM-dd}. شكراً لاشتراكك."
                : $"Payment processed on {paymentDateUtc.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture)}. Thank you for subscribing.",
        };
        if (!string.IsNullOrWhiteSpace(nextRenewalDateDisplay))
        {
            notes.Add(
                isRtl
                    ? $"سيتم تجديد اشتراكك تلقائياً بتاريخ {nextRenewalDateDisplay}."
                    : $"Your subscription will automatically renew on {nextRenewalDateDisplay}."
            );
        }

        var itemDescription = isRtl ? $"اشتراك {planName}" : $"{planName} Subscription";

        return new TransactionalDocumentModel(
            Kind: TransactionalDocumentKind.PaymentReceipt,
            DocumentNumber: receiptNumber,
            Title: isRtl ? "إيصال سداد" : "Payment Receipt",
            CurrencyCode: normalizedCurrency,
            IssuedAtUtc: paymentDateUtc,
            Issuer: new TransactionalContactBlock(
                Name: safeIssuerName,
                Country: tenantCountryCode,
                ReferenceCode: string.IsNullOrWhiteSpace(tenantCode) ? null : tenantCode
            ),
            Recipient: new TransactionalContactBlock(Name: userName, Email: userEmail),
            LineItems: [new TransactionalLineItem(itemDescription, 1m, amountPaid, amountPaid)],
            Subtotal: amountPaid,
            Total: amountPaid,
            Subtitle: isRtl ? "تأكيد سداد الاشتراك" : "Subscription Payment Confirmation",
            PaidAtUtc: paymentDateUtc,
            StatusLabel: isRtl ? "مدفوع" : "PAID",
            IsPaidStatus: true,
            PaymentMethod: isRtl ? "دفع إلكتروني" : "Online Payment",
            PaymentReference: string.IsNullOrWhiteSpace(paymentIntentId) ? null : paymentIntentId,
            AmountPaid: amountPaid,
            BalanceDue: 0m,
            MetadataFields: metadata,
            Notes: notes,
            Footnotes:
            [
                isRtl
                    ? "هذا إيصال إلكتروني صادر عن النظام ولا يتطلب توقيعاً."
                    : "This is a system-generated receipt. No signature required.",
            ]
        );
    }

    /// <summary>
    /// Builds a <see cref="TransactionalDocumentModel"/> for a user-generated platform
    /// subscription receipt/statement using already-redacted <see cref="DTOs.SubscriptionReceiptData"/>.
    /// </summary>
    public static TransactionalDocumentModel BuildSubscriptionReceiptModel(
        DTOs.SubscriptionReceiptData receipt,
        IReadOnlySet<string> restricted,
        string locale
    )
    {
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentNullException.ThrowIfNull(restricted);

        var isRtl = IsArabicLocale(locale);
        var hideTenantCode = SubscriptionExportRedactionHelper.IsTenantCodeRestricted(restricted);
        var docNumber = hideTenantCode
            ? $"SUB-{receipt.GeneratedAt:yyyyMMddHHmm}"
            : $"SUB-{receipt.TenantCode}-{receipt.GeneratedAt:yyyyMMdd}";

        var lineItems = new List<TransactionalLineItem>
        {
            new(
                Description: isRtl
                    ? $"الباقة الأساسية: {receipt.EditionName} ({LocalizeBillingCycle(receipt.Type, true)})"
                    : $"Base Plan: {receipt.EditionName} ({LocalizeBillingCycle(receipt.Type, false)})",
                Quantity: 1m,
                UnitPrice: receipt.BaseAmount,
                LineTotal: receipt.BaseAmount
            ),
        };

        foreach (var ov in receipt.OverrideLineItems)
        {
            var reasonSuffix = string.IsNullOrWhiteSpace(ov.Reason)
                ? string.Empty
                : $" — {ov.Reason}";
            lineItems.Add(
                new TransactionalLineItem(
                    Description: $"{ov.FeatureName}: {ov.OriginalValue} → {ov.OverrideValue}{reasonSuffix}",
                    Quantity: 1m,
                    UnitPrice: ov.CostInBillingCurrency,
                    LineTotal: ov.CostInBillingCurrency
                )
            );
        }

        var additionalBreakdown = new List<TransactionalBreakdownLine>();
        if (receipt.TotalAmountUsd > 0m)
        {
            additionalBreakdown.Add(
                new TransactionalBreakdownLine(
                    isRtl ? "المعادل بالدولار الأمريكي (USD)" : "USD Equivalent (USD)",
                    receipt.TotalAmountUsd
                )
            );
        }

        if (receipt.RefundAmount > 0m)
        {
            additionalBreakdown.Add(
                new TransactionalBreakdownLine(
                    isRtl ? $"الاسترداد ({receipt.RefundType})" : $"Refund ({receipt.RefundType})",
                    -receipt.RefundAmount,
                    IsHighlight: true
                )
            );
        }

        var metadata = new List<KeyValuePair<string, string>>
        {
            new(isRtl ? "الإصدار" : "Edition", receipt.EditionName),
            new(
                isRtl ? "دورة الفوترة" : "Billing Cycle",
                LocalizeBillingCycle(receipt.Type, isRtl)
            ),
            new(isRtl ? "العملة" : "Currency", receipt.Currency),
        };
        if (!string.IsNullOrWhiteSpace(receipt.PromotionName))
        {
            metadata.Add(new(isRtl ? "العرض الترويجي" : "Promotion", receipt.PromotionName));
        }
        if (!string.IsNullOrWhiteSpace(receipt.GeneratedBy))
        {
            metadata.Add(new(isRtl ? "أنشئ بواسطة" : "Generated By", receipt.GeneratedBy));
        }

        var notes = new List<string>();
        if (receipt.StartDate != default)
        {
            var startStr = receipt.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var endStr = receipt.EndDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                ?? (isRtl ? "غير محدد" : "Ongoing");
            notes.Add(
                isRtl
                    ? $"فترة الاشتراك: {startStr} ← {endStr}"
                    : $"Subscription Period: {startStr} → {endStr}"
            );
        }

        var isPaid = receipt.Status.Equals("Active", StringComparison.OrdinalIgnoreCase);
        var isOverdueOrVoid =
            receipt.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase)
            || receipt.Status.Equals("Suspended", StringComparison.OrdinalIgnoreCase);

        return new TransactionalDocumentModel(
            Kind: TransactionalDocumentKind.PaymentReceipt,
            DocumentNumber: docNumber,
            Title: isRtl ? "إيصال اشتراك" : "Subscription Receipt",
            CurrencyCode: receipt.Currency,
            IssuedAtUtc: receipt.GeneratedAt,
            Issuer: new TransactionalContactBlock(
                Name: isRtl ? "محرك الفوترة SCRIPE" : "SCRIPE Billing Engine",
                LegalName: isRtl ? "نظام الاشتراكات" : "Platform Subscriptions"
            ),
            Recipient: new TransactionalContactBlock(
                Name: receipt.TenantName,
                ReferenceCode: hideTenantCode ? null : receipt.TenantCode
            ),
            LineItems: lineItems,
            Subtotal: receipt.BaseAmount + receipt.OverrideSubtotal,
            Total: receipt.TotalAmount,
            Subtitle: isRtl ? "ملخص الاشتراك والتسعير" : "Subscription Summary & Pricing Statement",
            PeriodStartUtc: receipt.StartDate == default ? null : receipt.StartDate,
            PeriodEndUtc: receipt.EndDate,
            StatusLabel: receipt.Status,
            IsPaidStatus: isPaid,
            IsOverdueOrVoidStatus: isOverdueOrVoid,
            DiscountTotal: receipt.PromotionDiscount,
            AdditionalBreakdown: additionalBreakdown.Count > 0 ? additionalBreakdown : null,
            MetadataFields: metadata,
            Notes: notes.Count > 0 ? notes : null,
            Footnotes:
            [
                isRtl
                    ? "هذا إيصال إلكتروني صادر عن النظام."
                    : "This is a system-generated subscription receipt.",
            ]
        );
    }

    private static string? SubtitleOrEmpty(bool isWhiteLabel, bool isRtl) =>
        isWhiteLabel ? null : (isRtl ? "نظام الفوترة" : "Billing Engine");

    private static IReadOnlyList<TransactionalLineItem> BuildInvoiceLineItems(
        Invoice invoice,
        InvoicePdfRedactionHelper.RedactedInvoicePdfModel redacted,
        bool hideLineItems,
        bool hideLineQuantity,
        bool hideLineUnitPrice,
        bool hideLineTotal,
        bool hideTotal,
        bool isRtl
    )
    {
        if (hideLineItems)
        {
            return
            [
                new TransactionalLineItem(
                    Description: InvoicePdfRedactionHelper.RedactedPlaceholder,
                    Quantity: 0m,
                    UnitPrice: 0m,
                    LineTotal: 0m
                ),
            ];
        }

        if (invoice.LineItems is { Count: > 0 })
        {
            var items = new List<TransactionalLineItem>(invoice.LineItems.Count);
            var index = 0;
            foreach (var raw in invoice.LineItems)
            {
                var redactedItem =
                    index < redacted.LineItems.Count ? redacted.LineItems[index] : null;
                items.Add(
                    new TransactionalLineItem(
                        Description: redactedItem?.Description ?? raw.Description,
                        Quantity: hideLineQuantity ? 0m : raw.Quantity,
                        UnitPrice: hideLineUnitPrice ? 0m : raw.UnitPrice,
                        LineTotal: hideLineTotal ? 0m : raw.Total
                    )
                );
                index++;
            }

            return items;
        }

        var fallbackDescription = redacted.LineItems.FirstOrDefault()?.Description
            ?? (isRtl ? "اشتراك المنصة" : "Subscription");
        var fallbackAmount = hideTotal || hideLineTotal ? 0m : invoice.Total;

        return
        [
            new TransactionalLineItem(
                Description: fallbackDescription,
                Quantity: hideLineQuantity ? 0m : 1m,
                UnitPrice: hideLineUnitPrice ? 0m : fallbackAmount,
                LineTotal: fallbackAmount
            ),
        ];
    }

    private static string SanitizeTenantIssuerName(
        string? rawBrandName,
        bool isInternalTenant,
        bool isRtl
    )
    {
        if (
            string.IsNullOrWhiteSpace(rawBrandName)
            || (
                !isInternalTenant
                && rawBrandName.Trim().Equals("SCRIPE", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return isRtl ? "المؤسسة" : "Organization";
        }

        return rawBrandName.Trim();
    }

    private static string LocalizeInvoiceStatus(InvoiceStatus status, bool isRtl) =>
        isRtl
            ? status switch
            {
                InvoiceStatus.Paid => "مدفوعة",
                InvoiceStatus.Overdue => "متأخرة",
                InvoiceStatus.Void => "ملغاة",
                InvoiceStatus.Refunded => "مستردة",
                InvoiceStatus.Draft => "مسودة",
                _ => "قيد الانتظار",
            }
            : status.ToString().ToUpperInvariant();

    /// <summary>
    /// Localizes subscription billing cycles for English LTR and Arabic RTL documents.
    /// </summary>
    public static string LocalizeBillingCycle(string billingCycle, bool isRtl) =>
        isRtl
            ? billingCycle switch
            {
                "Monthly" => "شهري",
                "Yearly" or "Annual" => "سنوي",
                "Lifetime" => "مدى الحياة",
                _ => billingCycle,
            }
            : billingCycle switch
            {
                "Yearly" => "Annual",
                "Lifetime" => "One-Time (Lifetime)",
                _ => billingCycle,
            };

    private static bool IsArabicLocale(string? locale) =>
        !string.IsNullOrWhiteSpace(locale)
        && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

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
}
