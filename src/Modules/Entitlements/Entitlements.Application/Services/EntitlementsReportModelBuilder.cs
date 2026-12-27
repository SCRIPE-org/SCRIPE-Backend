using System.Globalization;
using Core.Application.Documents;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Services;

/// <summary>
/// Maps Entitlements subscription and revenue analytics datasets into technology-independent
/// <see cref="ReportDocumentModel"/> payloads for <see cref="IDocumentGenerationService"/> and
/// <see cref="IReportDatasetProvider"/> pipelines. Zero 3rd-contact rendering dependencies.
/// </summary>
public static class EntitlementsReportModelBuilder
{
    public const string SubscriptionsReportKey = "entitlements.subscriptions";
    public const string AnalyticsReportKey = "entitlements.analytics";

    /// <summary>
    /// Builds a canonical <see cref="ReportDocumentModel"/> for subscription lifecycle and revenue exports.
    /// </summary>
    public static ReportDocumentModel BuildSubscriptionsReportModel(
        SubscriptionExportData data,
        string locale,
        bool forTabularExport,
        string? scopeSummaryEn = null,
        string? scopeSummaryAr = null
    )
    {
        ArgumentNullException.ThrowIfNull(data);
        var isAr = IsArabicLocale(locale);
        var currency = StripLineBreaks(
            string.IsNullOrWhiteSpace(data.DisplayCurrency) ? "USD" : data.DisplayCurrency!
        );

        var filters = new List<KeyValuePair<string, string>>
        {
            new(isAr ? "عملة العرض" : "Display Currency", currency),
        };
        if (!string.IsNullOrWhiteSpace(data.FilterStatus) && data.FilterStatus != "all")
        {
            filters.Add(new(isAr ? "الحالة" : "Status", StripLineBreaks(data.FilterStatus!)));
        }
        if (!string.IsNullOrWhiteSpace(data.FilterType) && data.FilterType != "all")
        {
            filters.Add(new(isAr ? "النوع" : "Type", StripLineBreaks(data.FilterType!)));
        }
        if (!string.IsNullOrWhiteSpace(data.FilterEdition) && data.FilterEdition != "all")
        {
            filters.Add(new(isAr ? "الإصدار" : "Edition", StripLineBreaks(data.FilterEdition!)));
        }
        if (data.FilterExpiringInDays.HasValue)
        {
            filters.Add(
                new(
                    isAr ? "ينتهي خلال" : "Expiring Within",
                    isAr
                        ? $"{data.FilterExpiringInDays.Value} يوماً"
                        : $"{data.FilterExpiringInDays.Value} days"
                )
            );
        }

        var kpis = new List<ReportKpiCard>
        {
            new(
                isAr ? "إجمالي الاشتراكات" : "Total Subscriptions",
                data.TotalSubscriptions.ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? $"نشط: {data.ActiveCount:N0} • تجريبي: {data.TrialingCount:N0}"
                    : $"Active: {data.ActiveCount:N0} • Trialing: {data.TrialingCount:N0}",
                NexusDocumentPalette.InfoHex,
                true
            ),
            new(
                isAr ? $"الإيراد الشهري المتكرر ({currency})" : $"Total MRR ({currency})",
                $"{currency} {data.TotalMRR:N2}",
                isAr ? $"معلق: {data.SuspendedCount:N0}" : $"Suspended: {data.SuspendedCount:N0}",
                NexusDocumentPalette.SuccessHex,
                true
            ),
            new(
                isAr ? $"إجمالي الإيرادات ({currency})" : $"Gross Revenue ({currency})",
                $"{currency} {data.TotalRevenue:N2}",
                isAr
                    ? $"المسترد: {currency} {data.TotalRefunded:N2}"
                    : $"Refunded: {currency} {data.TotalRefunded:N2}",
                NexusDocumentPalette.PrimaryDarkHex,
                true
            ),
            new(
                isAr ? $"صافي الإيرادات ({currency})" : $"Net Revenue ({currency})",
                $"{currency} {data.NetRevenue:N2}",
                isAr ? $"ملغى: {data.CanceledCount:N0}" : $"Canceled: {data.CanceledCount:N0}",
                NexusDocumentPalette.SuccessHex,
                data.NetRevenue >= 0m
            ),
        };

        var charts = new List<ReportChartModel>();
        if (data.StatusDistribution.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    Title: isAr ? "توزيع حالات الاشتراك" : "Subscription Status Distribution",
                    Kind: ReportChartKind.Donut,
                    Points: data.StatusDistribution.Select(s => new ReportChartPoint(
                            s.Status,
                            s.Count
                        ))
                        .ToList(),
                    PrimarySeriesLabel: isAr ? "الاشتراكات" : "Subscriptions",
                    ValueFormat: "N0"
                )
            );
        }
        if (data.EditionDistribution.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    Title: isAr
                        ? $"الإيرادات حسب الإصدار ({currency})"
                        : $"Revenue by Edition ({currency})",
                    Kind: ReportChartKind.HorizontalBar,
                    Points: data.EditionDistribution.Take(8)
                        .Select(e => new ReportChartPoint(
                            e.EditionName,
                            (double)Math.Max(0m, e.TotalRevenue)
                        ))
                        .ToList(),
                    PrimarySeriesLabel: currency,
                    ValueFormat: "N2"
                )
            );
        }

        var subscriptionsSection = BuildSubscriptionsTableSection(data, currency, isAr);
        var sections = new List<ReportTableSection> { subscriptionsSection };

        if (!forTabularExport)
        {
            if (data.EditionDistribution.Count > 0)
            {
                sections.Add(BuildEditionDistributionSection(data, currency, isAr));
            }

            if (data.StatusDistribution.Count > 0 || data.TypeDistribution.Count > 0)
            {
                sections.Add(BuildStatusTypeDistributionSection(data, isAr));
            }
        }

        return new ReportDocumentModel(
            ReportKey: SubscriptionsReportKey,
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            Title: isAr ? "تقرير الاشتراكات والإيرادات" : "Subscriptions & Revenue Report",
            GeneratedAtUtc: data.GeneratedAt,
            Subtitle: isAr
                ? $"العملة المعروضة: {currency} • إجمالي السجلات: {data.TotalSubscriptions:N0}"
                : $"Display Currency: {currency} • Total Records: {data.TotalSubscriptions:N0}",
            CategoryBadge: isAr ? "تنفيذي • الاشتراكات" : "EXECUTIVE • ENTITLEMENTS",
            ScopeBadgeLabel: isAr
                ? scopeSummaryAr ?? "نطاق اشتراكات المنصة"
                : scopeSummaryEn ?? "Platform Subscriptions",
            GeneratedByDisplay: string.IsNullOrWhiteSpace(data.GeneratedBy)
                ? null
                : StripLineBreaks(data.GeneratedBy),
            PeriodFromUtc: data.FilterDateFrom,
            PeriodToUtc: data.FilterDateTo,
            AppliedFilters: filters,
            KpiCards: kpis,
            Charts: charts,
            Sections: sections,
            Orientation: DocumentOrientation.Landscape
        );
    }

    /// <summary>
    /// Builds a canonical <see cref="ReportDocumentModel"/> for revenue analytics exports and scheduled reports.
    /// </summary>
    public static ReportDocumentModel BuildAnalyticsReportModel(
        AnalyticsExportData data,
        string locale,
        bool forTabularExport,
        string? scopeSummaryEn = null,
        string? scopeSummaryAr = null
    )
    {
        ArgumentNullException.ThrowIfNull(data);
        var isAr = IsArabicLocale(locale);
        var currency = StripLineBreaks(
            string.IsNullOrWhiteSpace(data.Currency) ? "USD" : data.Currency
        );

        var filters = new List<KeyValuePair<string, string>>
        {
            new(isAr ? "العملة" : "Currency", currency),
        };

        var kpis = new List<ReportKpiCard>
        {
            new(
                isAr ? $"الإيراد الشهري المتكرر ({currency})" : $"Current MRR ({currency})",
                $"{currency} {data.CurrentMrr:N2}",
                isAr
                    ? $"ARR: {currency} {data.CurrentArr:N2}"
                    : $"ARR: {currency} {data.CurrentArr:N2}",
                NexusDocumentPalette.InfoHex,
                true
            ),
            new(
                isAr ? $"متوسط الإيراد لكل مستخدم ({currency})" : $"ARPU ({currency})",
                $"{currency} {data.Arpu:N2}",
                isAr
                    ? $"الاشتراكات النشطة: {data.ActiveSubscriptions:N0}"
                    : $"Active Subs: {data.ActiveSubscriptions:N0}",
                NexusDocumentPalette.SuccessHex,
                true
            ),
            new(
                isAr ? "معدل التحويل التجريبي" : "Trial Conversion",
                $"{data.TrialConversionRate:F1}%",
                isAr
                    ? $"التجريبية: {data.TrialSubscriptions:N0}"
                    : $"Trials: {data.TrialSubscriptions:N0}",
                NexusDocumentPalette.SuccessHex,
                true
            ),
            new(
                isAr ? "الاحتفاظ بصافي الإيرادات" : "Net Revenue Retention",
                $"{data.NetRevenueRetention:F1}%",
                isAr ? $"معدل الفقد: {data.ChurnRate:F1}%" : $"Churn: {data.ChurnRate:F1}%",
                data.ChurnRate > 10m
                    ? NexusDocumentPalette.WarningHex
                    : NexusDocumentPalette.SuccessHex,
                data.ChurnRate <= 10m,
                IsAlert: data.ChurnRate > 15m
            ),
        };

        var charts = new List<ReportChartModel>();
        if (data.MrrMovements.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    Title: isAr
                        ? $"حركة الإيراد الشهري المتكرر ({currency})"
                        : $"MRR Movement ({currency})",
                    Kind: ReportChartKind.Line,
                    Points: data.MrrMovements.Select(m => new ReportChartPoint(
                            m.Month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                            (double)m.MrrEnd,
                            (double)m.New
                        ))
                        .ToList(),
                    PrimarySeriesLabel: isAr ? "نهاية MRR" : "MRR End",
                    SecondarySeriesLabel: isAr ? "جديد" : "New MRR",
                    ValueFormat: "N2"
                )
            );
        }

        if (data.HealthScores.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    Title: isAr ? "درجة صحة المستأجرين" : "Tenant Health Scores",
                    Kind: ReportChartKind.HorizontalBar,
                    Points: data.HealthScores.Take(10)
                        .Select(h => new ReportChartPoint(h.TenantName, (double)h.HealthScore))
                        .ToList(),
                    PrimarySeriesLabel: isAr ? "الدرجة" : "Score",
                    ValueFormat: "N1"
                )
            );
        }

        var sections = new List<ReportTableSection>();
        var kpiOverviewSection = BuildAnalyticsKpiSection(data, currency, isAr);

        if (data.MrrMovements.Count > 0)
        {
            sections.Add(BuildMrrMovementSection(data, currency, isAr));
        }

        if (data.HealthScores.Count > 0)
        {
            sections.Add(BuildHealthScoresSection(data, currency, isAr));
        }

        if (data.CohortRows.Count > 0)
        {
            sections.Add(BuildCohortSection(data, isAr));
        }

        if (data.ForecastPoints.Count > 0)
        {
            sections.Add(BuildForecastSection(data, currency, isAr));
        }

        if (!forTabularExport || sections.Count == 0)
        {
            sections.Insert(0, kpiOverviewSection);
        }

        return new ReportDocumentModel(
            ReportKey: AnalyticsReportKey,
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            Title: isAr ? "تقرير تحليلات الإيرادات" : "Revenue Analytics Report",
            GeneratedAtUtc: data.GeneratedAt,
            Subtitle: isAr
                ? $"العملة: {currency} • الاشتراكات النشطة: {data.ActiveSubscriptions:N0}"
                : $"Currency: {currency} • Active Subscriptions: {data.ActiveSubscriptions:N0}",
            CategoryBadge: isAr ? "تنفيذي • التحليلات" : "EXECUTIVE • ANALYTICS",
            ScopeBadgeLabel: isAr
                ? scopeSummaryAr ?? "تحليلات الإيرادات"
                : scopeSummaryEn ?? "Revenue Analytics",
            GeneratedByDisplay: string.IsNullOrWhiteSpace(data.GeneratedBy)
                ? null
                : StripLineBreaks(data.GeneratedBy),
            PeriodFromUtc: data.PeriodFrom,
            PeriodToUtc: data.PeriodTo,
            AppliedFilters: filters,
            KpiCards: kpis,
            Charts: charts,
            Sections: sections,
            Orientation: DocumentOrientation.Landscape
        );
    }

    private static ReportTableSection BuildSubscriptionsTableSection(
        SubscriptionExportData data,
        string currency,
        bool isAr
    )
    {
        var cols = new List<ReportColumnSpec>
        {
            new("index", "#", "#", ReportColumnKind.Number, RelativeWidth: 0.5f, AlignRight: true),
            new(
                "tenantName",
                "Tenant",
                "المستأجر",
                ReportColumnKind.Text,
                RelativeWidth: 1.5f,
                IsBold: true
            ),
            new("editionName", "Edition", "الإصدار", ReportColumnKind.Text, RelativeWidth: 1.2f),
            new("status", "Status", "الحالة", ReportColumnKind.StatusBadge, RelativeWidth: 0.9f),
            new("type", "Type", "النوع", ReportColumnKind.Text, RelativeWidth: 0.9f),
            new("currency", "Currency", "العملة", ReportColumnKind.Text, RelativeWidth: 0.7f),
            new(
                "totalAmount",
                $"Amount ({currency})",
                $"المبلغ ({currency})",
                ReportColumnKind.Currency,
                currency,
                1.1f,
                true
            ),
            new("baseAmount", "Base", "الأساسي", ReportColumnKind.Currency, currency, 1f, true),
            new(
                "adjustmentAmount",
                "Adjustment",
                "التعديل",
                ReportColumnKind.Currency,
                currency,
                0.9f,
                true
            ),
            new("promotionName", "Promotion", "العرض", ReportColumnKind.Text, RelativeWidth: 1f),
            new(
                "promotionDiscount",
                "Discount",
                "الخصم",
                ReportColumnKind.Currency,
                currency,
                0.9f,
                true
            ),
            new("startDate", "Start Date", "تاريخ البدء", ReportColumnKind.Date, RelativeWidth: 1f),
            new("endDate", "End Date", "تاريخ الانتهاء", ReportColumnKind.Date, RelativeWidth: 1f),
            new(
                "daysUntilExpiry",
                "Days Left",
                "الأيام المتبقية",
                ReportColumnKind.Number,
                RelativeWidth: 0.8f,
                AlignRight: true
            ),
            new(
                "refundType",
                "Refund Type",
                "نوع الاسترداد",
                ReportColumnKind.Text,
                RelativeWidth: 0.9f
            ),
            new(
                "refundAmount",
                "Refund Amount",
                "مبلغ الاسترداد",
                ReportColumnKind.Currency,
                currency,
                1f,
                true
            ),
        };

        var rows = data
            .Rows.Select(r =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["index"] = r.Index.ToString(CultureInfo.InvariantCulture),
                        ["tenantName"] = r.TenantName,
                        ["editionName"] = r.EditionName,
                        ["status"] = r.Status,
                        ["type"] = r.Type,
                        ["currency"] = r.Currency,
                        ["totalAmount"] = r.TotalAmount.ToString(
                            "F2",
                            CultureInfo.InvariantCulture
                        ),
                        ["baseAmount"] = r.BaseAmount.ToString("F2", CultureInfo.InvariantCulture),
                        ["adjustmentAmount"] = r.AdjustmentAmount.ToString(
                            "F2",
                            CultureInfo.InvariantCulture
                        ),
                        ["promotionName"] = r.PromotionName,
                        ["promotionDiscount"] = r.PromotionDiscount.ToString(
                            "F2",
                            CultureInfo.InvariantCulture
                        ),
                        ["startDate"] =
                            r.StartDate == default
                                ? null
                                : r.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        ["endDate"] = r.EndDate?.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ),
                        ["daysUntilExpiry"] = r.DaysUntilExpiry?.ToString(
                            CultureInfo.InvariantCulture
                        ),
                        ["refundType"] = r.RefundType,
                        ["refundAmount"] = r.RefundAmount?.ToString(
                            "F2",
                            CultureInfo.InvariantCulture
                        ),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "الاشتراكات" : "Subscriptions",
            Columns: cols,
            Rows: rows,
            EmptyMessage: isAr ? "لا توجد اشتراكات مطابقة." : "No matching subscriptions found."
        );
    }

    private static ReportTableSection BuildEditionDistributionSection(
        SubscriptionExportData data,
        string currency,
        bool isAr
    )
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "edition",
                "Edition",
                "الإصدار",
                ReportColumnKind.Text,
                RelativeWidth: 2f,
                IsBold: true
            ),
            new(
                "count",
                "Subscriptions",
                "عدد الاشتراكات",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "revenue",
                $"Revenue ({currency})",
                $"الإيرادات ({currency})",
                ReportColumnKind.Currency,
                currency,
                1.5f,
                true
            ),
        };

        var rows = data
            .EditionDistribution.Select(e =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["edition"] = e.EditionName,
                        ["count"] = e.Count.ToString(CultureInfo.InvariantCulture),
                        ["revenue"] = e.TotalRevenue.ToString("F2", CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "توزيع الإصدارات" : "Edition Breakdown",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildStatusTypeDistributionSection(
        SubscriptionExportData data,
        bool isAr
    )
    {
        var cols = new List<ReportColumnSpec>
        {
            new("dimension", "Dimension", "البعد", ReportColumnKind.Text, RelativeWidth: 1f),
            new(
                "label",
                "Category",
                "الفئة",
                ReportColumnKind.Text,
                RelativeWidth: 1.5f,
                IsBold: true
            ),
            new(
                "count",
                "Count",
                "العدد",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "percentage",
                "Share (%)",
                "النسبة (%)",
                ReportColumnKind.Percent,
                RelativeWidth: 1f,
                AlignRight: true
            ),
        };

        var rows = new List<IReadOnlyDictionary<string, string?>>();
        foreach (var s in data.StatusDistribution)
        {
            rows.Add(
                new Dictionary<string, string?>
                {
                    ["dimension"] = isAr ? "الحالة" : "Status",
                    ["label"] = s.Status,
                    ["count"] = s.Count.ToString(CultureInfo.InvariantCulture),
                    ["percentage"] = s.Percentage.ToString("F1", CultureInfo.InvariantCulture),
                }
            );
        }
        foreach (var t in data.TypeDistribution)
        {
            rows.Add(
                new Dictionary<string, string?>
                {
                    ["dimension"] = isAr ? "النوع" : "Type",
                    ["label"] = t.Type,
                    ["count"] = t.Count.ToString(CultureInfo.InvariantCulture),
                    ["percentage"] = t.Percentage.ToString("F1", CultureInfo.InvariantCulture),
                }
            );
        }

        return new ReportTableSection(
            Title: isAr ? "التوزيع حسب الحالة والنوع" : "Status & Type Breakdown",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildAnalyticsKpiSection(
        AnalyticsExportData data,
        string currency,
        bool isAr
    )
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "metric",
                "Metric",
                "المؤشر",
                ReportColumnKind.Text,
                RelativeWidth: 2f,
                IsBold: true
            ),
            new(
                "value",
                "Value",
                "القيمة",
                ReportColumnKind.Text,
                RelativeWidth: 1.5f,
                AlignRight: true
            ),
        };

        var rows = new List<IReadOnlyDictionary<string, string?>>
        {
            new Dictionary<string, string?>
            {
                ["metric"] = isAr
                    ? $"الإيراد الشهري المتكرر ({currency})"
                    : $"Current MRR ({currency})",
                ["value"] = $"{currency} {data.CurrentMrr:N2}",
            },
            new Dictionary<string, string?>
            {
                ["metric"] = isAr
                    ? $"الإيراد السنوي المتكرر ({currency})"
                    : $"Current ARR ({currency})",
                ["value"] = $"{currency} {data.CurrentArr:N2}",
            },
            new Dictionary<string, string?>
            {
                ["metric"] = isAr ? $"متوسط الإيراد لكل مستخدم ({currency})" : $"ARPU ({currency})",
                ["value"] = $"{currency} {data.Arpu:N2}",
            },
            new Dictionary<string, string?>
            {
                ["metric"] = isAr ? "الاشتراكات النشطة" : "Active Subscriptions",
                ["value"] = data.ActiveSubscriptions.ToString("N0", CultureInfo.InvariantCulture),
            },
            new Dictionary<string, string?>
            {
                ["metric"] = isAr ? "الاشتراكات التجريبية" : "Trial Subscriptions",
                ["value"] = data.TrialSubscriptions.ToString("N0", CultureInfo.InvariantCulture),
            },
            new Dictionary<string, string?>
            {
                ["metric"] = isAr ? "معدل التحويل التجريبي" : "Trial Conversion Rate",
                ["value"] = $"{data.TrialConversionRate:F1}%",
            },
            new Dictionary<string, string?>
            {
                ["metric"] = isAr ? "معدل الفقد" : "Churn Rate",
                ["value"] = $"{data.ChurnRate:F1}%",
            },
            new Dictionary<string, string?>
            {
                ["metric"] = isAr ? "الاحتفاظ بصافي الإيرادات" : "Net Revenue Retention",
                ["value"] = $"{data.NetRevenueRetention:F1}%",
            },
        };

        return new ReportTableSection(
            Title: isAr ? "ملخص المؤشرات" : "Executive KPIs",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildMrrMovementSection(
        AnalyticsExportData data,
        string currency,
        bool isAr
    )
    {
        var cols = new List<ReportColumnSpec>
        {
            new("month", "Month", "الشهر", ReportColumnKind.Text, RelativeWidth: 1f, IsBold: true),
            new(
                "mrrStart",
                "MRR Start",
                "بداية MRR",
                ReportColumnKind.Currency,
                currency,
                1f,
                true
            ),
            new("new", "New", "جديد", ReportColumnKind.Currency, currency, 0.9f, true),
            new("expansion", "Expansion", "توسع", ReportColumnKind.Currency, currency, 0.9f, true),
            new(
                "contraction",
                "Contraction",
                "انكماش",
                ReportColumnKind.Currency,
                currency,
                0.9f,
                true
            ),
            new("churn", "Churn", "فقد", ReportColumnKind.Currency, currency, 0.9f, true),
            new(
                "reactivation",
                "Reactivation",
                "إعادة تفعيل",
                ReportColumnKind.Currency,
                currency,
                0.9f,
                true
            ),
            new("mrrEnd", "MRR End", "نهاية MRR", ReportColumnKind.Currency, currency, 1f, true),
            new(
                "netChange",
                "Net Change",
                "صافي التغير",
                ReportColumnKind.Currency,
                currency,
                1f,
                true
            ),
        };

        var rows = data
            .MrrMovements.Select(m =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["month"] = m.Month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                        ["mrrStart"] = m.MrrStart.ToString("F2", CultureInfo.InvariantCulture),
                        ["new"] = m.New.ToString("F2", CultureInfo.InvariantCulture),
                        ["expansion"] = m.Expansion.ToString("F2", CultureInfo.InvariantCulture),
                        ["contraction"] = m.Contraction.ToString(
                            "F2",
                            CultureInfo.InvariantCulture
                        ),
                        ["churn"] = m.Churn.ToString("F2", CultureInfo.InvariantCulture),
                        ["reactivation"] = m.Reactivation.ToString(
                            "F2",
                            CultureInfo.InvariantCulture
                        ),
                        ["mrrEnd"] = m.MrrEnd.ToString("F2", CultureInfo.InvariantCulture),
                        ["netChange"] = m.NetChange.ToString("F2", CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "حركة الإيراد الشهري" : "MRR Movement",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildHealthScoresSection(
        AnalyticsExportData data,
        string currency,
        bool isAr
    )
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "tenantName",
                "Tenant",
                "المستأجر",
                ReportColumnKind.Text,
                RelativeWidth: 1.6f,
                IsBold: true
            ),
            new(
                "healthScore",
                "Health Score",
                "درجة الصحة",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "riskLevel",
                "Risk Level",
                "مستوى المخاطرة",
                ReportColumnKind.StatusBadge,
                RelativeWidth: 1f
            ),
            new(
                "currentMrr",
                "Current MRR",
                "MRR الحالي",
                ReportColumnKind.Currency,
                currency,
                1.1f,
                true
            ),
            new(
                "activeSubs",
                "Active Subs",
                "الاشتراكات النشطة",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
            new(
                "activeUsers",
                "Active Users",
                "المستخدمون النشطون",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
        };

        var rows = data
            .HealthScores.Select(h =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["tenantName"] = h.TenantName,
                        ["healthScore"] = h.HealthScore.ToString(
                            "F1",
                            CultureInfo.InvariantCulture
                        ),
                        ["riskLevel"] = h.RiskLevel,
                        ["currentMrr"] = h.CurrentMrr.ToString("F2", CultureInfo.InvariantCulture),
                        ["activeSubs"] = h.ActiveSubscriptions.ToString(
                            CultureInfo.InvariantCulture
                        ),
                        ["activeUsers"] = h.ActiveUserCount.ToString(CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "صحة المستأجرين" : "Health Scores",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildCohortSection(AnalyticsExportData data, bool isAr)
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "cohort",
                "Cohort Month",
                "شهر الفوج",
                ReportColumnKind.Text,
                RelativeWidth: 1.2f,
                IsBold: true
            ),
            new(
                "initialCount",
                "Initial Tenants",
                "العدد المبدئي",
                ReportColumnKind.Number,
                RelativeWidth: 1f,
                AlignRight: true
            ),
        };

        var rows = data
            .CohortRows.Select(c =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["cohort"] = c.CohortMonth.ToString(
                            "yyyy-MM",
                            CultureInfo.InvariantCulture
                        ),
                        ["initialCount"] = c.InitialCount.ToString(CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "الاحتفاظ بالأفواج" : "Cohort Retention",
            Columns: cols,
            Rows: rows
        );
    }

    private static ReportTableSection BuildForecastSection(
        AnalyticsExportData data,
        string currency,
        bool isAr
    )
    {
        var cols = new List<ReportColumnSpec>
        {
            new(
                "month",
                "Month",
                "الشهر",
                ReportColumnKind.Text,
                RelativeWidth: 1.2f,
                IsBold: true
            ),
            new(
                "projected",
                "Projected MRR",
                "MRR المتوقع",
                ReportColumnKind.Currency,
                currency,
                1.2f,
                true
            ),
            new(
                "lower",
                "Lower Bound",
                "الحد الأدنى",
                ReportColumnKind.Currency,
                currency,
                1.1f,
                true
            ),
            new(
                "upper",
                "Upper Bound",
                "الحد الأعلى",
                ReportColumnKind.Currency,
                currency,
                1.1f,
                true
            ),
        };

        var rows = data
            .ForecastPoints.Select(f =>
                (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["month"] = f.Month.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                        ["projected"] = f.Mrr.ToString("F2", CultureInfo.InvariantCulture),
                        ["lower"] = f.LowerBound?.ToString("F2", CultureInfo.InvariantCulture),
                        ["upper"] = f.UpperBound?.ToString("F2", CultureInfo.InvariantCulture),
                    }
            )
            .ToList();

        return new ReportTableSection(
            Title: isAr ? "التوقعات المالية" : "Revenue Forecast",
            Columns: cols,
            Rows: rows
        );
    }

    private static string StripLineBreaks(string value) =>
        value
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Replace("\u2028", " ", StringComparison.Ordinal)
            .Replace("\u2029", " ", StringComparison.Ordinal)
            .Replace("\u0085", " ", StringComparison.Ordinal)
            .Trim();

    private static bool IsArabicLocale(string? locale) =>
        !string.IsNullOrWhiteSpace(locale)
        && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);
}
