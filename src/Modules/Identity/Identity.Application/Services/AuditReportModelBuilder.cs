using System.Globalization;
using Core.Application.Documents;
using Core.Application.DTOs;

namespace Identity.Application.Services;

/// <summary>
/// Maps Identity audit and dashboard telemetry (<see cref="AuditExportData"/>) into technology-independent
/// <see cref="ReportDocumentModel"/> payloads for <see cref="IDocumentGenerationService"/> and
/// <see cref="IReportDatasetProvider"/> pipelines. Zero 3rd-contact rendering dependencies.
/// </summary>
public static partial class AuditReportModelBuilder
{
    public const string AuditLogsReportKey = "identity.audit-logs";

    /// <summary>
    /// Supported logical scopes for audit and dashboard telemetry reports.
    /// </summary>
    public enum AuditReportScope
    {
        Audit = 0,
        Overview = 1,
        Analytics = 2,
        Security = 3,
    }

    /// <summary>
    /// Builds a canonical <see cref="ReportDocumentModel"/> for the specified audit/dashboard scope.
    /// </summary>
    public static ReportDocumentModel Build(
        AuditExportData data,
        AuditReportScope scope,
        string locale,
        bool forTabularExport,
        string? scopeSummaryEn = null,
        string? scopeSummaryAr = null
    )
    {
        ArgumentNullException.ThrowIfNull(data);
        var isAr = IsArabicLocale(locale);

        var filters = BuildAppliedFilters(data, isAr);
        var kpis = BuildKpis(data, scope, isAr);
        var charts = BuildCharts(data, scope, isAr);
        var sections = BuildSections(data, scope, forTabularExport, isAr);

        var (titleEn, titleAr, badgeEn, badgeAr, defaultScopeEn, defaultScopeAr) = scope switch
        {
            AuditReportScope.Overview => (
                "Dashboard Overview Report",
                "تقرير النظرة العامة للوحة التحكم",
                "EXECUTIVE • OVERVIEW",
                "تنفيذي • النظرة العامة",
                "Overview Telemetry",
                "مؤشرات النظرة العامة"
            ),
            AuditReportScope.Analytics => (
                "Identity Activity Analytics Report",
                "تقرير تحليلات نشاط الهوية",
                "EXECUTIVE • ANALYTICS",
                "تنفيذي • التحليلات",
                "Activity Analytics",
                "تحليلات النشاط"
            ),
            AuditReportScope.Security => (
                "Security Telemetry & Threat Report",
                "تقرير القياس الأمني والتهديدات",
                "SECURITY • TELEMETRY",
                "الأمان • التهديدات",
                "Security Events",
                "الأحداث الأمنية"
            ),
            _ => (
                "Audit Trail & Compliance Report",
                "تقرير سجل التدقيق والامتثال",
                "OPERATIONAL • AUDIT",
                "تشغيلي • التدقيق",
                "Audit Log Trail",
                "سجل التدقيق"
            ),
        };

        var artifactClass =
            scope == AuditReportScope.Audit
                ? DocumentArtifactClass.OperationalReport
                : DocumentArtifactClass.ExecutiveReport;

        return new ReportDocumentModel(
            ReportKey: AuditLogsReportKey,
            ArtifactClass: artifactClass,
            Title: isAr ? titleAr : titleEn,
            GeneratedAtUtc: data.GeneratedAt,
            Subtitle: isAr
                ? $"إجمالي الأحداث: {data.TotalEvents:N0} • نسبة النجاح: {data.SuccessRate:F1}%"
                : $"Total Events: {data.TotalEvents:N0} • Success Rate: {data.SuccessRate:F1}%",
            CategoryBadge: isAr ? badgeAr : badgeEn,
            ScopeBadgeLabel: isAr
                ? scopeSummaryAr ?? defaultScopeAr
                : scopeSummaryEn ?? defaultScopeEn,
            GeneratedByDisplay: string.IsNullOrWhiteSpace(data.GeneratedBy)
                ? null
                : data.GeneratedBy,
            PeriodFromUtc: data.FilterDateFrom,
            PeriodToUtc: data.FilterDateTo,
            AppliedFilters: filters,
            KpiCards: kpis,
            Charts: charts,
            Sections: sections,
            Orientation: DocumentOrientation.Landscape
        );
    }

    private static List<KeyValuePair<string, string>> BuildAppliedFilters(
        AuditExportData data,
        bool isAr
    )
    {
        var filters = new List<KeyValuePair<string, string>>();
        if (!string.IsNullOrWhiteSpace(data.FilterEventType))
            filters.Add(new(isAr ? "نوع الحدث" : "Event Type", data.FilterEventType));
        if (!string.IsNullOrWhiteSpace(data.FilterUsername))
            filters.Add(new(isAr ? "المستخدم" : "Username", data.FilterUsername));
        if (!string.IsNullOrWhiteSpace(data.FilterEntityType))
            filters.Add(new(isAr ? "نوع الكيان" : "Entity Type", data.FilterEntityType));
        if (!string.IsNullOrWhiteSpace(data.FilterSearch))
            filters.Add(new(isAr ? "البحث" : "Search", data.FilterSearch));
        if (data.FilterIsSuccess.HasValue)
        {
            filters.Add(
                new(
                    isAr ? "الحالة" : "Outcome",
                    data.FilterIsSuccess.Value
                        ? (isAr ? "ناجح" : "Success")
                        : (isAr ? "فاشل" : "Failure")
                )
            );
        }

        return filters;
    }

    private static List<ReportKpiCard> BuildKpis(
        AuditExportData data,
        AuditReportScope scope,
        bool isAr
    ) =>
        [
            new(
                isAr ? "إجمالي الأحداث" : "Total Events",
                data.TotalEvents.ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? $"الناجحة: {data.SuccessCount:N0} • الفاشلة: {data.FailureCount:N0}"
                    : $"Success: {data.SuccessCount:N0} • Failed: {data.FailureCount:N0}",
                NexusDocumentPalette.InfoHex,
                true
            ),
            new(
                isAr ? "نسبة النجاح" : "Success Rate",
                $"{data.SuccessRate:F1}%",
                !string.IsNullOrWhiteSpace(data.PeakHour)
                    ? (isAr ? $"ساعة الذروة: {data.PeakHour}" : $"Peak Hour: {data.PeakHour}")
                    : null,
                data.FailureCount > data.SuccessCount
                    ? NexusDocumentPalette.WarningHex
                    : NexusDocumentPalette.SuccessHex,
                data.SuccessRate >= 90.0,
                IsAlert: scope == AuditReportScope.Security && data.FailureCount > 0
            ),
            new(
                isAr ? "المستخدمون الفريدون" : "Unique Users",
                data.UniqueUsers.ToString("N0", CultureInfo.InvariantCulture),
                !string.IsNullOrWhiteSpace(data.TopEventType)
                    ? (isAr ? $"الأكثر: {data.TopEventType}" : $"Top: {data.TopEventType}")
                    : null,
                NexusDocumentPalette.PrimaryDarkHex,
                true
            ),
            new(
                isAr ? "عناوين IP الفريدة" : "Unique IPs",
                data.UniqueIPs.ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? $"أحداث الأمان: {data.SecurityEvents.Count:N0}"
                    : $"Security Types: {data.SecurityEvents.Count:N0}",
                scope == AuditReportScope.Security
                    ? NexusDocumentPalette.WarningHex
                    : NexusDocumentPalette.PrimaryDarkHex,
                true
            ),
        ];

    private static List<ReportChartModel> BuildCharts(
        AuditExportData data,
        AuditReportScope scope,
        bool isAr
    )
    {
        var charts = new List<ReportChartModel>();

        if (data.EventDistribution.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    Title: isAr ? "توزيع أنواع الأحداث" : "Event Type Distribution",
                    Kind: ReportChartKind.Donut,
                    Points: data.EventDistribution.Take(8)
                        .Select(e => new ReportChartPoint(e.EventType, e.Count))
                        .ToList(),
                    PrimarySeriesLabel: isAr ? "الأحداث" : "Events",
                    ValueFormat: "N0"
                )
            );
        }

        if (data.DailyActivity.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    Title: isAr ? "النشاط اليومي" : "Daily Activity Trend",
                    Kind: ReportChartKind.Line,
                    Points: data.DailyActivity.Select(d => new ReportChartPoint(
                            d.Date.ToString("MM-dd", CultureInfo.InvariantCulture),
                            d.Success,
                            d.Failure
                        ))
                        .ToList(),
                    PrimarySeriesLabel: isAr ? "ناجح" : "Success",
                    SecondarySeriesLabel: isAr ? "فاشل" : "Failure",
                    ValueFormat: "N0"
                )
            );
        }

        if (scope == AuditReportScope.Security && data.TopIPs.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    Title: isAr ? "أكثر عناوين IP نشاطاً" : "Top Source IPs",
                    Kind: ReportChartKind.HorizontalBar,
                    Points: data.TopIPs.Take(8)
                        .Select(ip => new ReportChartPoint(ip.IpAddress, ip.EventCount))
                        .ToList(),
                    PrimarySeriesLabel: isAr ? "المحاولات" : "Events",
                    ValueFormat: "N0"
                )
            );
        }
        else if (data.TopUsers.Count > 0)
        {
            charts.Add(
                new ReportChartModel(
                    Title: isAr ? "أكثر المستخدمين نشاطاً" : "Top Active Users",
                    Kind: ReportChartKind.HorizontalBar,
                    Points: data.TopUsers.Take(8)
                        .Select(u => new ReportChartPoint(u.Username, u.EventCount))
                        .ToList(),
                    PrimarySeriesLabel: isAr ? "الأحداث" : "Events",
                    ValueFormat: "N0"
                )
            );
        }

        return charts;
    }

    private static bool IsArabicLocale(string? locale) =>
        !string.IsNullOrWhiteSpace(locale)
        && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);
}
