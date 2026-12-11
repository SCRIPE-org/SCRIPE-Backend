using System.Globalization;
using Core.Application.Documents;
using CRM.Application.DTOs.Reports;

namespace CRM.Infrastructure.Reporting;

public sealed partial class CrmCommercialReportDatasetProvider
{
    private static string? ResolveRequestedCurrency(IReadOnlyDictionary<string, string>? filters)
    {
        var raw = TryGetFilter(filters, "currency") ?? TryGetFilter(filters, "currencyCode");
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        var normalized = raw.Trim().ToUpperInvariant();
        return normalized is "ALL" or "ALL_BUCKETS" or "CONVERTED" ? null : normalized;
    }

    private static DateTime? TryParseFilterDate(
        IReadOnlyDictionary<string, string>? filters,
        params string[] keys
    )
    {
        foreach (var key in keys)
        {
            var raw = TryGetFilter(filters, key);
            if (
                !string.IsNullOrWhiteSpace(raw)
                && DateTime.TryParse(
                    raw,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed
                )
            )
                return parsed;
        }
        return null;
    }

    private static IReadOnlyList<KeyValuePair<string, string>>? BuildAppliedFilters(
        ReportExecutionContext context,
        string? currency,
        DateTime? periodFrom,
        DateTime? periodTo,
        bool isAr
    )
    {
        var list = new List<KeyValuePair<string, string>>();
        if (!string.IsNullOrWhiteSpace(currency))
            list.Add(new(isAr ? "العملة" : "Currency", currency));
        if (TryGetFilter(context.Filters, "pipelineId") is { } pipelineId)
            list.Add(new(isAr ? "المسار" : "Pipeline", pipelineId));
        if (TryGetFilter(context.Filters, "ownerId") is { } ownerId)
            list.Add(new(isAr ? "المالك" : "Owner", ownerId));
        if (periodFrom.HasValue)
            list.Add(
                new(
                    isAr ? "من تاريخ" : "From",
                    periodFrom.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                )
            );
        if (periodTo.HasValue)
            list.Add(
                new(
                    isAr ? "إلى تاريخ" : "To",
                    periodTo.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                )
            );
        if (!string.IsNullOrWhiteSpace(context.Search))
            list.Add(new(isAr ? "بحث" : "Search", context.Search.Trim()));

        return list.Count > 0 ? list : null;
    }

    private static string? TryGetFilter(IReadOnlyDictionary<string, string>? filters, string key)
    {
        if (filters is null)
            return null;
        foreach (var kv in filters)
        {
            if (
                kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(kv.Value)
            )
                return kv.Value.Trim();
        }
        return null;
    }

    private static IReadOnlyList<string> BuildFootnotes(
        PipelineReportDto report,
        string? requestedCurrency,
        bool isAr
    )
    {
        var notes = new List<string>
        {
            requestedCurrency is null
                ? (
                    isAr
                        ? "يتم تطبيق عزل صارم للعملات — لا يتم جمع المبالغ عبر رموز عملات مختلفة بدون تحويل."
                        : "Strict currency isolation enforced — amounts are never summed across distinct currency codes without FX conversion."
                )
                : (
                    isAr
                        ? $"تم تحويل جميع مبالغ الصفقات إلى العملة المستهدفة ({requestedCurrency}) وفق أسعار الصرف المعتمدة."
                        : $"All pipeline amounts normalized to target currency ({requestedCurrency}) using configured FX rates."
                ),
        };

        if (report.IsAmountMasked)
        {
            notes.Add(
                isAr
                    ? "تم إخفاء الحقول المالية وفق سياسة أمان الحقول (FLS) لحساب المستخدم الحالي."
                    : "Monetary columns are redacted per Field-Level Security (FLS) policy for the active actor."
            );
        }

        return notes;
    }
}
