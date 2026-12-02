using Core.Application.Abstractions;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Services;

/// <summary>
/// Shared field-level security (FLS) redaction helpers for subscription multi-format exports
/// (CSV, Excel, PDF) and single-tenant subscription receipt PDFs.
/// </summary>
public static class SubscriptionExportRedactionHelper
{
    /// <summary>
    /// Placeholder written into non-nullable display strings when a field is restricted.
    /// </summary>
    public const string RedactedPlaceholder = "[REDACTED]";

    private const string ResourceName = "subscriptions";

    /// <summary>
    /// Resolves restricted field keys for the <c>subscriptions</c> resource.
    /// Returns an empty set when no resolver is supplied or the caller is the protected system admin.
    /// </summary>
    public static async Task<IReadOnlySet<string>> ResolveRestrictedFieldsAsync(
        IRestrictedFieldsResolver? resolver,
        ICurrentUser? currentUser,
        CancellationToken ct = default
    )
    {
        if (resolver is null || currentUser?.IsSystemProtectedAdmin == true)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var fields = await resolver.GetRestrictedFieldsAsync(ResourceName, ct);
        return fields.Count == 0
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(fields, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Scrubs restricted subscription columns, filter echoes, summary KPIs, and distributions
    /// from <see cref="SubscriptionExportData"/> prior to CSV, Excel, or PDF serialization.
    /// </summary>
    public static SubscriptionExportData ScrubExport(
        SubscriptionExportData data,
        IReadOnlySet<string> restricted
    )
    {
        if (restricted.Count == 0)
        {
            return data;
        }

        var hideTenantName = IsAny(restricted, "tenantName");
        var hideEdition = IsAny(restricted, "editionName", "edition");
        var hideStatus = IsAny(restricted, "status");
        var hideType = IsAny(restricted, "type");
        var hideCurrency = IsAny(restricted, "currency", "displayCurrency");
        var hideTotalAmount = IsAny(restricted, "totalAmount");
        var hideTotalAmountUsd = IsAny(restricted, "totalAmountUsd");
        var hideExchangeRate = IsAny(restricted, "exchangeRateToUsd");
        var hideBaseAmount = IsAny(restricted, "baseAmount");
        var hideAdjustment = IsAny(restricted, "adjustmentAmount");
        var hidePromoName = IsAny(restricted, "promotionName", "appliedPromotionName");
        var hidePromoDiscount = IsAny(restricted, "promotionDiscount");
        var hideStartDate = IsAny(restricted, "startDate");
        var hideEndDate = IsAny(restricted, "endDate");
        var hideDaysUntilExpiry = hideEndDate || IsAny(restricted, "daysUntilExpiry");
        var hideDowngraded = IsAny(restricted, "isDowngraded");
        var hideExpiryBehavior = IsAny(restricted, "expiryBehavior");
        var hideCreatedAt = IsAny(restricted, "createdAt");
        var hideRefundType = IsAny(restricted, "refundType");
        var hideRefundAmount = IsAny(restricted, "refundAmount");
        var hideRefundedAt = IsAny(restricted, "refundedAt");
        var hideGeneratedBy = IsAny(restricted, "generatedBy", "username", "userName");

        var hideAnyAmount = hideTotalAmount || hideTotalAmountUsd;
        var hideMrr = hideAnyAmount || IsAny(restricted, "totalMrr", "mrr");
        var hideRevenue = hideAnyAmount || IsAny(restricted, "totalRevenue", "revenue");
        var hideTotalRefunded = hideRefundAmount || IsAny(restricted, "totalRefunded");
        var hideNetRevenue = hideRevenue || hideTotalRefunded || IsAny(restricted, "netRevenue");

        var scrubbedRows = data
            .Rows.Select(r =>
                r with
                {
                    TenantName = hideTenantName ? RedactedPlaceholder : r.TenantName,
                    EditionName = hideEdition ? RedactedPlaceholder : r.EditionName,
                    Status = hideStatus ? RedactedPlaceholder : r.Status,
                    Type = hideType ? RedactedPlaceholder : r.Type,
                    Currency = hideCurrency ? RedactedPlaceholder : r.Currency,
                    TotalAmount = hideTotalAmount ? 0m : r.TotalAmount,
                    TotalAmountUsd = hideTotalAmountUsd ? 0m : r.TotalAmountUsd,
                    ExchangeRateToUsd = hideExchangeRate ? 0m : r.ExchangeRateToUsd,
                    BaseAmount = hideBaseAmount ? 0m : r.BaseAmount,
                    AdjustmentAmount = hideAdjustment ? 0m : r.AdjustmentAmount,
                    PromotionName = hidePromoName ? null : r.PromotionName,
                    PromotionDiscount = hidePromoDiscount ? 0m : r.PromotionDiscount,
                    StartDate = hideStartDate ? default : r.StartDate,
                    EndDate = hideEndDate ? null : r.EndDate,
                    IsDowngraded = !hideDowngraded && r.IsDowngraded,
                    ExpiryBehavior = hideExpiryBehavior ? RedactedPlaceholder : r.ExpiryBehavior,
                    CreatedAt = hideCreatedAt ? default : r.CreatedAt,
                    DaysUntilExpiry = hideDaysUntilExpiry ? null : r.DaysUntilExpiry,
                    RefundType = hideRefundType ? "None" : r.RefundType,
                    RefundAmount = hideRefundAmount ? null : r.RefundAmount,
                    RefundedAt = hideRefundedAt ? null : r.RefundedAt,
                }
            )
            .ToList();

        IReadOnlyList<CurrencyDistribution> currencyDist =
            hideCurrency ? Array.Empty<CurrencyDistribution>()
            : hideTotalAmount
                ? data.CurrencyDistribution.Select(c => c with { TotalAmount = 0m }).ToList()
            : data.CurrencyDistribution;

        IReadOnlyList<EditionDistribution> editionDist =
            hideEdition ? Array.Empty<EditionDistribution>()
            : hideRevenue
                ? data.EditionDistribution.Select(e => e with { TotalRevenue = 0m }).ToList()
            : data.EditionDistribution;

        return new SubscriptionExportData
        {
            FilterStatus = hideStatus ? null : data.FilterStatus,
            FilterType = hideType ? null : data.FilterType,
            FilterEdition = hideEdition ? null : data.FilterEdition,
            DisplayCurrency = hideCurrency ? RedactedPlaceholder : data.DisplayCurrency,
            FilterDateFrom = hideCreatedAt ? null : data.FilterDateFrom,
            FilterDateTo = hideCreatedAt ? null : data.FilterDateTo,
            FilterExpiringInDays = hideDaysUntilExpiry ? null : data.FilterExpiringInDays,
            GeneratedAt = data.GeneratedAt,
            GeneratedBy = hideGeneratedBy ? null : data.GeneratedBy,
            Rows = scrubbedRows,
            TotalSubscriptions = data.TotalSubscriptions,
            ActiveCount = hideStatus ? 0 : data.ActiveCount,
            TrialingCount = hideStatus ? 0 : data.TrialingCount,
            SuspendedCount = hideStatus ? 0 : data.SuspendedCount,
            CanceledCount = hideStatus ? 0 : data.CanceledCount,
            TotalMRR = hideMrr ? 0m : data.TotalMRR,
            TotalRevenue = hideRevenue ? 0m : data.TotalRevenue,
            TotalRefunded = hideTotalRefunded ? 0m : data.TotalRefunded,
            NetRevenue = hideNetRevenue ? 0m : data.NetRevenue,
            StatusDistribution = hideStatus ? [] : data.StatusDistribution,
            TypeDistribution = hideType ? [] : data.TypeDistribution,
            CurrencyDistribution = currencyDist,
            EditionDistribution = editionDist,
        };
    }

    /// <summary>
    /// Scrubs restricted subscription receipt fields and override line items from
    /// <see cref="SubscriptionReceiptData"/> prior to PDF serialization.
    /// </summary>
    public static SubscriptionReceiptData ScrubReceipt(
        SubscriptionReceiptData data,
        IReadOnlySet<string> restricted
    )
    {
        if (restricted.Count == 0)
        {
            return data;
        }

        var hideTenantName = IsAny(restricted, "tenantName");
        var hideTenantCode = IsAny(restricted, "tenantCode", "tenantId");
        var hideEdition = IsAny(restricted, "editionName", "edition");
        var hideType = IsAny(restricted, "type");
        var hideStatus = IsAny(restricted, "status");
        var hideCurrency = IsAny(restricted, "currency");
        var hideStartDate = IsAny(restricted, "startDate");
        var hideEndDate = IsAny(restricted, "endDate");
        var hideBaseAmount = IsAny(restricted, "baseAmount");
        var hideOverrides = IsAny(restricted, "overrideLineItems", "overrides", "adjustmentAmount");
        var hideOverrideSubtotal = hideOverrides || IsAny(restricted, "overrideSubtotal");
        var hidePromoName = IsAny(restricted, "promotionName", "appliedPromotionName");
        var hidePromoDiscount = IsAny(restricted, "promotionDiscount");
        var hideTotalAmount = IsAny(restricted, "totalAmount");
        var hideTotalAmountUsd = IsAny(restricted, "totalAmountUsd");
        var hideExchangeRate = hideCurrency || IsAny(restricted, "exchangeRateToUsd");
        var hideRefundType = IsAny(restricted, "refundType");
        var hideRefundAmount = IsAny(restricted, "refundAmount");
        var hideGeneratedBy = IsAny(restricted, "generatedBy", "username", "userName");

        var hideFeatureName = IsAny(restricted, "featureName", "overrideLineItems.featureName");
        var hideOriginalValue = IsAny(
            restricted,
            "originalValue",
            "overrideLineItems.originalValue"
        );
        var hideOverrideValue = IsAny(
            restricted,
            "overrideValue",
            "overrideLineItems.overrideValue"
        );
        var hideCostUsd = IsAny(restricted, "costAmountUsd", "overrideLineItems.costAmountUsd");
        var hideCostBilling = IsAny(
            restricted,
            "costInBillingCurrency",
            "overrideLineItems.costInBillingCurrency"
        );
        var hideReason = IsAny(restricted, "reason", "overrideLineItems.reason");

        var overrides = hideOverrides
            ? new List<OverrideCostLineItem>()
            : data
                .OverrideLineItems.Select(item =>
                    item with
                    {
                        FeatureName = hideFeatureName ? RedactedPlaceholder : item.FeatureName,
                        OriginalValue = hideOriginalValue
                            ? RedactedPlaceholder
                            : item.OriginalValue,
                        OverrideValue = hideOverrideValue
                            ? RedactedPlaceholder
                            : item.OverrideValue,
                        CostAmountUsd = hideCostUsd ? 0m : item.CostAmountUsd,
                        CostInBillingCurrency = hideCostBilling ? 0m : item.CostInBillingCurrency,
                        Reason = hideReason ? null : item.Reason,
                    }
                )
                .ToList();

        return new SubscriptionReceiptData
        {
            TenantName = hideTenantName ? RedactedPlaceholder : data.TenantName,
            TenantCode = hideTenantCode ? RedactedPlaceholder : data.TenantCode,
            EditionName = hideEdition ? RedactedPlaceholder : data.EditionName,
            Type = hideType ? RedactedPlaceholder : data.Type,
            Status = hideStatus ? RedactedPlaceholder : data.Status,
            Currency = hideCurrency ? RedactedPlaceholder : data.Currency,
            StartDate = hideStartDate ? default : data.StartDate,
            EndDate = hideEndDate ? null : data.EndDate,
            BaseAmount = hideBaseAmount ? 0m : data.BaseAmount,
            OverrideLineItems = overrides,
            OverrideSubtotal = hideOverrideSubtotal ? 0m : data.OverrideSubtotal,
            PromotionName = hidePromoName ? null : data.PromotionName,
            PromotionDiscount = hidePromoDiscount ? 0m : data.PromotionDiscount,
            TotalAmount = hideTotalAmount ? 0m : data.TotalAmount,
            TotalAmountUsd = hideTotalAmountUsd ? 0m : data.TotalAmountUsd,
            ExchangeRateToUsd = hideExchangeRate ? 0m : data.ExchangeRateToUsd,
            RefundType = hideRefundType ? "None" : data.RefundType,
            RefundAmount = hideRefundAmount ? 0m : data.RefundAmount,
            GeneratedAt = data.GeneratedAt,
            GeneratedBy = hideGeneratedBy ? null : data.GeneratedBy,
        };
    }

    /// <summary>
    /// Returns whether the tenant code field is restricted and therefore must be stripped from filenames.
    /// </summary>
    public static bool IsTenantCodeRestricted(IReadOnlySet<string> restricted) =>
        IsAny(restricted, "tenantCode", "tenantId");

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
