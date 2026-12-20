using System.Globalization;
using Compliance.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Documents;

namespace Compliance.Application.Services;

/// <summary>
/// Builds the canonical executive <see cref="ReportDocumentModel"/> for the Compliance Dashboard
/// (<c>compliance.dashboard</c>), shared between <c>ComplianceDashboardReportDatasetProvider</c>
/// and <c>ExportComplianceDashboardQueryHandler</c>.
/// </summary>
public sealed class ComplianceDashboardDatasetBuilder(
    IDataSubjectRequestRepository dsrRepo,
    IConsentSnapshotRepository snapshotRepo,
    IRegulationProfileRepository regulationRepo,
    IIdEncryptionService idEncryption,
    ITenantInfoResolver tenantInfoResolver
)
{
    public async Task<ReportDocumentModel> BuildModelAsync(
        Guid? scopedTenantId,
        string locale = "en",
        DateTime? periodFromUtc = null,
        DateTime? periodToUtc = null,
        DocumentFormat requestedFormat = DocumentFormat.Pdf,
        DocumentOrientation? orientation = null,
        string? generatedByDisplay = null,
        string? scopeSummaryEn = null,
        string? scopeSummaryAr = null,
        int maxRows = 500,
        CancellationToken ct = default
    )
    {
        var isAr =
            !string.IsNullOrWhiteSpace(locale)
            && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        var now = DateTime.UtcNow;
        var recentTake = Math.Clamp(maxRows, 1, 100);
        var summary = await dsrRepo.GetDashboardSummaryAsync(
            scopedTenantId,
            now,
            recentTake: recentTake,
            ct
        );

        var slaPercent =
            summary.TotalCompletedCount > 0
                ? Math.Round(
                    (double)summary.CompletedOnTimeCount / summary.TotalCompletedCount * 100,
                    1
                )
                : 100.0;

        var consentOptInRate = 0;
        var subjectsRequiringReConsent = 0;
        if (scopedTenantId.HasValue)
        {
            var optInCounts = await snapshotRepo.GetOptInRatesAsync(scopedTenantId.Value, ct);
            var totalOptIns = optInCounts.Values.DefaultIfEmpty(0).Sum();
            var purposeCount = optInCounts.Count;
            consentOptInRate =
                purposeCount > 0 ? (int)Math.Round((double)totalOptIns / purposeCount) : 0;

            var reConsentSubjects = await snapshotRepo.GetSubjectsRequiringReConsentAsync(
                scopedTenantId.Value,
                ct
            );
            subjectsRequiringReConsent = reConsentSubjects.Count;
        }

        var purposeSummaries = await snapshotRepo.GetPurposeSummaryAsync(
            scopedTenantId,
            Math.Clamp(maxRows, 1, 200),
            ct
        );
        var regulations = await regulationRepo.GetAllActiveAsync(ct);

        var recentTenantIds = summary
            .RecentDsrs.Where(d => d.TenantId.HasValue)
            .Select(d => d.TenantId!.Value)
            .Distinct()
            .ToList();
        var tenantInfoMap =
            recentTenantIds.Count > 0
                ? await tenantInfoResolver.GetByIdsAsync(recentTenantIds, ct)
                : new Dictionary<Guid, TenantBasicInfo>();

        var kpis = new List<ReportKpiCard>
        {
            new(
                isAr ? "طلبات DSR المفتوحة" : "Open DSRs",
                summary.OpenCount.ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? $"{summary.PendingCount:N0} قيد الانتظار"
                    : $"{summary.PendingCount:N0} pending review",
                NexusDocumentPalette.InfoHex,
                true
            ),
            new(
                isAr ? "طلبات متجاوزة للموعد" : "Overdue DSRs",
                summary.OverdueCount.ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? (summary.OverdueCount > 0 ? "تتطلب معالجة فورية" : "ضمن المواعيد القانونية")
                    : (
                        summary.OverdueCount > 0
                            ? "Requires immediate action"
                            : "Within statutory SLA"
                    ),
                summary.OverdueCount > 0
                    ? NexusDocumentPalette.DestructiveHex
                    : NexusDocumentPalette.SuccessHex,
                summary.OverdueCount == 0
            ),
            new(
                isAr ? "الالتزام بمستوى الخدمة (SLA)" : "SLA Compliance",
                $"{slaPercent:F1}%",
                isAr
                    ? $"{summary.CompletedOnTimeCount:N0} / {summary.TotalCompletedCount:N0} في الموعد"
                    : $"{summary.CompletedOnTimeCount:N0} / {summary.TotalCompletedCount:N0} on time",
                slaPercent >= 90.0
                    ? NexusDocumentPalette.SuccessHex
                    : NexusDocumentPalette.WarningHex,
                slaPercent >= 90.0
            ),
            new(
                isAr ? "معدل الموافقة وإعادة التأكيد" : "Consent & Re-Consent",
                scopedTenantId.HasValue
                    ? consentOptInRate.ToString("N0", CultureInfo.InvariantCulture)
                    : purposeSummaries
                        .Sum(p => p.GrantedCount)
                        .ToString("N0", CultureInfo.InvariantCulture),
                isAr
                    ? $"{subjectsRequiringReConsent:N0} بحاجة لإعادة الموافقة"
                    : $"{subjectsRequiringReConsent:N0} require re-consent",
                NexusDocumentPalette.LightAccentTextHex,
                subjectsRequiringReConsent == 0
            ),
        };

        var inProgressOpen = Math.Max(0, summary.OpenCount - summary.PendingCount);
        var charts = new List<ReportChartModel>
        {
            new(
                isAr ? "توزيع حالة طلبات أصحاب البيانات" : "DSR Lifecycle & SLA Posture",
                ReportChartKind.HorizontalBar,
                [
                    new(
                        isAr ? "قيد الانتظار" : "Pending",
                        summary.PendingCount,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[2]
                    ),
                    new(
                        isAr ? "قيد المعالجة" : "Active / In Progress",
                        inProgressOpen,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[0]
                    ),
                    new(
                        isAr ? "متجاوز للموعد" : "Overdue",
                        summary.OverdueCount,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[4]
                    ),
                    new(
                        isAr ? "مكتمل في الموعد" : "Completed On Time",
                        summary.CompletedOnTimeCount,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[1]
                    ),
                ],
                isAr
                    ? "ملخص صف الطلبات والامتثال للمهلة القانونية"
                    : "Active queue vs SLA completions",
                ValueFormat: "N0"
            ),
        };

        if (purposeSummaries.Count > 0)
        {
            charts.Add(
                new(
                    isAr ? "حالة الموافقات حسب الغرض" : "Consent Snapshots by Purpose",
                    ReportChartKind.Bar,
                    purposeSummaries
                        .Take(8)
                        .Select(
                            (p, idx) =>
                                new ReportChartPoint(
                                    string.IsNullOrWhiteSpace(p.PurposeName)
                                        ? p.PurposeKey
                                        : p.PurposeName,
                                    p.GrantedCount,
                                    ColorHex: NexusDocumentPalette.CvdChartPalette[
                                        idx % NexusDocumentPalette.CvdChartPalette.Count
                                    ]
                                )
                        )
                        .ToList(),
                    isAr
                        ? "عدد الموافقات الممنوحة لكل غرض"
                        : "Granted consent snapshots per purpose",
                    ValueFormat: "N0"
                )
            );
        }

        var dsrRows = summary
            .RecentDsrs.Select(d =>
            {
                var tenantName = d.TenantId.HasValue
                    ? (
                        tenantInfoMap.TryGetValue(d.TenantId.Value, out var info)
                            ? info.Name
                            : "Unknown"
                    )
                    : (isAr ? "على مستوى المنصة" : "Platform");

                return (IReadOnlyDictionary<string, string?>)
                    new Dictionary<string, string?>
                    {
                        ["dsrId"] = idEncryption.Encrypt(d.Id),
                        ["subjectEmail"] = d.SubjectEmail,
                        ["subjectType"] = d.SubjectType.ToString(),
                        ["requestType"] = d.RequestType.ToString(),
                        ["status"] = d.Status.ToString(),
                        ["regulation"] = d.RegulationCode,
                        ["deadlineUtc"] = d.Deadline.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ),
                        ["tenant"] = tenantName,
                    };
            })
            .ToList();

        var dsrSection = new ReportTableSection(
            Title: isAr
                ? "أحدث طلبات أصحاب البيانات المفتوحة"
                : "Recent Open Data Subject Requests",
            Columns:
            [
                new("dsrId", "DSR ID", "معرف الطلب", ReportColumnKind.Text, RelativeWidth: 1.2f),
                new(
                    "subjectEmail",
                    "Subject Email",
                    "بريد صاحب البيانات",
                    ReportColumnKind.Text,
                    RelativeWidth: 1.8f
                ),
                new(
                    "subjectType",
                    "Subject Type",
                    "نوع صاحب البيانات",
                    ReportColumnKind.StatusBadge,
                    RelativeWidth: 0.9f
                ),
                new(
                    "requestType",
                    "Request Type",
                    "نوع الطلب",
                    ReportColumnKind.StatusBadge,
                    RelativeWidth: 0.9f
                ),
                new(
                    "status",
                    "Status",
                    "الحالة",
                    ReportColumnKind.StatusBadge,
                    RelativeWidth: 0.9f
                ),
                new(
                    "regulation",
                    "Regulation",
                    "اللائحة",
                    ReportColumnKind.Text,
                    RelativeWidth: 0.9f
                ),
                new(
                    "deadlineUtc",
                    "Deadline (UTC)",
                    "الموعد النهائي",
                    ReportColumnKind.Date,
                    RelativeWidth: 1.0f
                ),
                new("tenant", "Tenant", "المستأجر", ReportColumnKind.Text, RelativeWidth: 1.2f),
            ],
            Rows: dsrRows,
            EmptyMessage: isAr
                ? "لا توجد طلبات مفتوحة حالياً."
                : "No open Data Subject Requests found for this scope."
        );

        var consentSection = new ReportTableSection(
            Title: isAr ? "ملخص أغراض الموافقة" : "Consent Purpose Summary",
            Columns:
            [
                new(
                    "purposeKey",
                    "Purpose Key",
                    "مفتاح الغرض",
                    ReportColumnKind.Text,
                    RelativeWidth: 1.4f
                ),
                new(
                    "purposeName",
                    "Purpose Name",
                    "اسم الغرض",
                    ReportColumnKind.Text,
                    RelativeWidth: 1.8f
                ),
                new(
                    "granted",
                    "Granted",
                    "ممنوحة",
                    ReportColumnKind.Number,
                    RelativeWidth: 0.8f,
                    AlignRight: true
                ),
                new(
                    "withdrawn",
                    "Withdrawn",
                    "مسحوبة",
                    ReportColumnKind.Number,
                    RelativeWidth: 0.8f,
                    AlignRight: true
                ),
                new(
                    "reConsent",
                    "Requires Re-Consent",
                    "يتطلب إعادة موافقة",
                    ReportColumnKind.Number,
                    RelativeWidth: 1.0f,
                    AlignRight: true
                ),
            ],
            Rows: purposeSummaries
                .Select(p =>
                    (IReadOnlyDictionary<string, string?>)
                        new Dictionary<string, string?>
                        {
                            ["purposeKey"] = p.PurposeKey,
                            ["purposeName"] = p.PurposeName,
                            ["granted"] = p.GrantedCount.ToString(CultureInfo.InvariantCulture),
                            ["withdrawn"] = p.WithdrawnCount.ToString(CultureInfo.InvariantCulture),
                            ["reConsent"] = p.RequiresReConsentCount.ToString(
                                CultureInfo.InvariantCulture
                            ),
                        }
                )
                .ToList(),
            EmptyMessage: isAr
                ? "لا توجد سجلات موافقة لهذا النطاق."
                : "No consent snapshot records found for this scope."
        );

        var regSection = new ReportTableSection(
            Title: isAr ? "الأطر التنظيمية النشطة" : "Active Regulatory Frameworks",
            Columns:
            [
                new("code", "Code", "الرمز", ReportColumnKind.StatusBadge, RelativeWidth: 0.9f),
                new("name", "Regulation", "اللائحة", ReportColumnKind.Text, RelativeWidth: 1.8f),
                new(
                    "jurisdiction",
                    "Jurisdiction",
                    "النطاق القضائي",
                    ReportColumnKind.Text,
                    RelativeWidth: 1.3f
                ),
                new(
                    "dsrDays",
                    "DSR SLA (Days)",
                    "مهلة الطلب (أيام)",
                    ReportColumnKind.Number,
                    RelativeWidth: 0.9f,
                    AlignRight: true
                ),
                new(
                    "consentVersion",
                    "Consent Version",
                    "إصدار الموافقة",
                    ReportColumnKind.Text,
                    RelativeWidth: 1.0f
                ),
            ],
            Rows: regulations
                .Select(r =>
                    (IReadOnlyDictionary<string, string?>)
                        new Dictionary<string, string?>
                        {
                            ["code"] = r.Code,
                            ["name"] = r.Name,
                            ["jurisdiction"] = r.Jurisdiction ?? string.Empty,
                            ["dsrDays"] = r.DsrDeadlineDays.ToString(CultureInfo.InvariantCulture),
                            ["consentVersion"] = r.CurrentConsentVersion ?? "1.0",
                        }
                )
                .ToList(),
            EmptyMessage: isAr ? "لا توجد لوائح نشطة." : "No active regulation profiles configured."
        );

        IReadOnlyList<ReportTableSection> sections = requestedFormat
            is DocumentFormat.Csv
                or DocumentFormat.Tsv
            ?
            [
                BuildUnifiedCsvSection(
                    summary,
                    slaPercent,
                    consentOptInRate,
                    subjectsRequiringReConsent,
                    regulations.Count,
                    dsrRows,
                    isAr
                ),
            ]
            : [dsrSection, consentSection, regSection];

        var scopeLabel = isAr
            ? (
                !string.IsNullOrWhiteSpace(scopeSummaryAr)
                    ? scopeSummaryAr
                    : (scopedTenantId.HasValue ? "نطاق المستأجر المحدد" : "نطاق المنصة بالكامل")
            )
            : (
                !string.IsNullOrWhiteSpace(scopeSummaryEn)
                    ? scopeSummaryEn
                    : (
                        scopedTenantId.HasValue
                            ? "Tenant-Scoped Compliance"
                            : "Platform-Wide Compliance"
                    )
            );

        var filters = new List<KeyValuePair<string, string>>
        {
            new(
                isAr ? "النطاق" : "Scope",
                scopedTenantId.HasValue
                    ? idEncryption.Encrypt(scopedTenantId.Value)
                    : (isAr ? "الكل" : "All Tenants")
            ),
        };
        if (periodFromUtc.HasValue)
        {
            filters.Add(
                new(
                    isAr ? "من" : "From (UTC)",
                    periodFromUtc.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                )
            );
        }
        if (periodToUtc.HasValue)
        {
            filters.Add(
                new(
                    isAr ? "إلى" : "To (UTC)",
                    periodToUtc.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                )
            );
        }

        return new ReportDocumentModel(
            ReportKey: "compliance.dashboard",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            Title: isAr
                ? "تقرير لوحة الامتثال والحوكمة"
                : "Compliance Posture & Governance Dashboard",
            GeneratedAtUtc: now,
            Subtitle: isAr
                ? "مؤشرات طلبات أصحاب البيانات (DSR) والالتزام بالمهل والموافقات واللوائح"
                : "DSR SLA telemetry, consent posture, and regulatory framework coverage",
            CategoryBadge: isAr ? "تنفيذي • الامتثال" : "EXECUTIVE • COMPLIANCE",
            ScopeBadgeLabel: scopeLabel,
            GeneratedByDisplay: generatedByDisplay,
            PeriodFromUtc: periodFromUtc,
            PeriodToUtc: periodToUtc,
            AppliedFilters: filters,
            KpiCards: kpis,
            Charts: charts,
            Sections: sections,
            Footnotes:
            [
                isAr
                    ? "تم احتساب مقاييس لوحة الامتثال عبر تجميع مباشر على قاعدة البيانات دون تحميل حزم تصدير DSR."
                    : "Metrics aggregated via server-side projection without materializing encrypted DSR export payloads.",
            ],
            Orientation: orientation ?? DocumentOrientation.Portrait
        );
    }

    private static ReportTableSection BuildUnifiedCsvSection(
        DsrDashboardSummary summary,
        double slaPercent,
        int consentOptInRate,
        int subjectsRequiringReConsent,
        int activeRegulationsCount,
        IReadOnlyList<IReadOnlyDictionary<string, string?>> dsrRows,
        bool isAr
    )
    {
        var rows = new List<IReadOnlyDictionary<string, string?>>
        {
            new Dictionary<string, string?>
            {
                ["recordKind"] = "KPI_SUMMARY",
                ["metricOrDsrId"] = "ComplianceDashboardSummary",
                ["statusOrType"] =
                    $"SLA={slaPercent:F1}% | ActiveRegulations={activeRegulationsCount}",
                ["subjectEmail"] = string.Empty,
                ["detail"] =
                    $"Open={summary.OpenCount};Pending={summary.PendingCount};Overdue={summary.OverdueCount};Completed={summary.TotalCompletedCount};OnTime={summary.CompletedOnTimeCount};OptInRate={consentOptInRate};ReConsent={subjectsRequiringReConsent}",
                ["regulation"] = "ALL",
                ["deadlineUtc"] = string.Empty,
                ["tenant"] = string.Empty,
            },
        };

        foreach (var d in dsrRows)
        {
            rows.Add(
                new Dictionary<string, string?>
                {
                    ["recordKind"] = "OPEN_DSR",
                    ["metricOrDsrId"] = d.GetValueOrDefault("dsrId"),
                    ["statusOrType"] =
                        $"{d.GetValueOrDefault("requestType")} / {d.GetValueOrDefault("status")}",
                    ["subjectEmail"] = d.GetValueOrDefault("subjectEmail"),
                    ["detail"] = d.GetValueOrDefault("subjectType"),
                    ["regulation"] = d.GetValueOrDefault("regulation"),
                    ["deadlineUtc"] = d.GetValueOrDefault("deadlineUtc"),
                    ["tenant"] = d.GetValueOrDefault("tenant"),
                }
            );
        }

        return new ReportTableSection(
            Title: isAr
                ? "ملخص لوحة الامتثال والطلبات المفتوحة"
                : "Compliance Dashboard Summary & Open DSRs",
            Columns:
            [
                new("recordKind", "Record Kind", "نوع السجل"),
                new("metricOrDsrId", "Metric / DSR ID", "المؤشر / معرف الطلب"),
                new("statusOrType", "Type / Status", "النوع / الحالة"),
                new("subjectEmail", "Subject Email", "بريد صاحب البيانات"),
                new("detail", "Details", "التفاصيل"),
                new("regulation", "Regulation", "اللائحة"),
                new("deadlineUtc", "Deadline (UTC)", "الموعد النهائي"),
                new("tenant", "Tenant", "المستأجر"),
            ],
            Rows: rows
        );
    }
}
