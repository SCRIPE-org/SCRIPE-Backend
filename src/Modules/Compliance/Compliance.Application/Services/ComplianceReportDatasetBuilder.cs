using System.Globalization;
using System.Text.Json;
using Compliance.Domain.Entities;
using Compliance.Domain.Interfaces;
using Compliance.Domain.Specifications;
using Core.Application.Abstractions;
using Core.Application.Documents;

namespace Compliance.Application.Services;

/// <summary>
/// Builds rich, FLS-redacted <see cref="ReportDocumentModel"/> datasets for persisted
/// <see cref="ComplianceReport"/> snapshots and on-demand <c>compliance.audit-report</c>
/// exports, backing both <see cref="Compliance.Application.Queries.Reports.DownloadComplianceReportQueryHandler"/>
/// and <c>ComplianceReportDatasetProvider</c>.
/// </summary>
public sealed class ComplianceReportDatasetBuilder(
    IComplianceReportRepository reportRepo,
    IDataSubjectRequestRepository? dsrRepo = null,
    IConsentSnapshotRepository? snapshotRepo = null,
    IRegulationProfileRepository? regulationRepo = null,
    IRetentionPolicyRepository? retentionPolicyRepo = null,
    IRetentionExecutionRepository? retentionExecRepo = null,
    IDataInventoryRepository? dataInventoryRepo = null,
    IIdEncryptionService? idEncryption = null,
    IRestrictedFieldsResolver? restrictedFieldsResolver = null
)
{
    public const string ReportKeyValue = "compliance.audit-report";

    public async Task<ReportDocumentModel> BuildForReportAsync(
        ComplianceReport report,
        ComplianceReportExportRedactionHelper.ProjectedComplianceReport projected,
        string locale = "en",
        DocumentFormat requestedFormat = DocumentFormat.Pdf,
        string? generatedByDisplay = null,
        int maxRows = 500,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(projected);

        var isAr =
            !string.IsNullOrWhiteSpace(locale)
            && locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);
        var now = projected.ExportedAt ?? DateTime.UtcNow;
        var boundedMaxRows = Math.Clamp(maxRows, 1, 5_000);

        var redacted = ComplianceReportExportRedactionHelper.RedactedPlaceholder;
        var safeTitle = !string.IsNullOrWhiteSpace(projected.Title)
            ? projected.Title!
            : (isAr ? "تقرير الامتثال" : "Compliance Report");
        var safeSubtitle =
            projected.ReportTypeRedacted || string.IsNullOrWhiteSpace(projected.ReportType)
                ? (
                    isAr
                        ? "تقرير امتثال خاضع لسياسات أمان الحقول"
                        : "Field-Level Security Enforced Report"
                )
                : projected.ReportType!;

        var effectiveReport = report;
        if (
            projected.Regulation is not null
            && report.RegulationProfile is null
            && report.RegulationProfileId.HasValue
            && regulationRepo is not null
        )
        {
            var resolvedReg = await regulationRepo.GetByIdAsync(
                report.RegulationProfileId.Value,
                ct
            );
            if (resolvedReg is not null)
            {
                effectiveReport = new ComplianceReport
                {
                    Id = report.Id,
                    TenantId = report.TenantId,
                    ReportType = report.ReportType,
                    Title = report.Title,
                    RegulationProfileId = report.RegulationProfileId,
                    RegulationProfile = resolvedReg,
                    PeriodStart = report.PeriodStart,
                    PeriodEnd = report.PeriodEnd,
                    IsReady = report.IsReady,
                    GeneratedAt = report.GeneratedAt,
                };
            }
        }

        var domainSections = await CollectDomainSectionsAsync(
            effectiveReport,
            projected,
            isAr,
            boundedMaxRows,
            ct
        );

        var metadataSection = BuildMetadataSection(projected, isAr, redacted);
        var kpis = BuildKpis(projected, domainSections, isAr, redacted);

        IReadOnlyList<ReportTableSection> sections = requestedFormat
            is DocumentFormat.Csv
                or DocumentFormat.Tsv
            ? [BuildUnifiedCsvSection(projected, domainSections, isAr, redacted)]
            : [metadataSection, .. domainSections.Sections];

        var filters = new List<KeyValuePair<string, string>>();
        if (projected.ReportType is not null)
        {
            filters.Add(new(isAr ? "نوع التقرير" : "Report Type", projected.ReportType));
        }
        if (projected.Regulation is not null)
        {
            filters.Add(new(isAr ? "اللائحة" : "Regulation", projected.Regulation));
        }
        if (projected.TenantId is not null)
        {
            filters.Add(
                new(
                    isAr ? "نطاق المستأجر" : "Tenant Scope",
                    string.IsNullOrEmpty(projected.TenantId)
                        ? (isAr ? "المنصة" : "Platform")
                        : projected.TenantId
                )
            );
        }

        return new ReportDocumentModel(
            ReportKey: ReportKeyValue,
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            Title: safeTitle,
            GeneratedAtUtc: projected.GeneratedAt ?? now,
            Subtitle: safeSubtitle,
            CategoryBadge: isAr ? "امتثال • تدقيق" : "COMPLIANCE • AUDIT",
            ScopeBadgeLabel: projected.TenantId is null
                ? null
                : (
                    report.TenantId.HasValue
                        ? (isAr ? "تقرير مستأجر" : "Tenant Report")
                        : (isAr ? "تقرير منصة" : "Platform Report")
                ),
            GeneratedByDisplay: generatedByDisplay,
            PeriodFromUtc: projected.PeriodStart,
            PeriodToUtc: projected.PeriodEnd,
            AppliedFilters: filters.Count > 0 ? filters : null,
            KpiCards: kpis,
            Charts: domainSections.Charts,
            Sections: sections,
            Footnotes:
            [
                isAr
                    ? "يتم تطبيق تقييد أمان الحقول (FLS) وعزل المستأجر على جميع صفوف التقرير."
                    : "Field-Level Security (FLS) redaction and strict tenant isolation enforced.",
            ],
            Orientation: DocumentOrientation.Portrait
        );
    }

    public async Task<byte[]> BuildJsonBytesAsync(
        ComplianceReport report,
        ComplianceReportExportRedactionHelper.ProjectedComplianceReport projected,
        int maxRows = 500,
        CancellationToken ct = default
    )
    {
        var domainSections = await CollectDomainSectionsAsync(
            report,
            projected,
            isAr: false,
            Math.Clamp(maxRows, 1, 5_000),
            ct
        );

        var payload = new
        {
            reportId = projected.ReportId,
            reportType = projected.ReportType,
            title = projected.Title,
            regulation = projected.Regulation,
            periodStart = projected.PeriodStart,
            periodEnd = projected.PeriodEnd,
            generatedAt = projected.GeneratedAt,
            exportedAt = projected.ExportedAt,
            tenantId = projected.TenantId,
            status = projected.Status,
            summary = new
            {
                dsrCount = domainSections.DsrRowCount,
                consentPurposeCount = domainSections.ConsentPurposeCount,
                retentionPolicyCount = domainSections.RetentionPolicyCount,
                dataInventoryCount = domainSections.DataInventoryCount,
            },
            sections = domainSections.Sections.Select(s => new
            {
                title = s.Title,
                columns = s.Columns.Select(c => c.Key),
                rows = s.Rows,
            }),
        };

        var json = JsonSerializer.Serialize(
            payload,
            new JsonSerializerOptions { WriteIndented = true }
        );
        return System.Text.Encoding.UTF8.GetBytes(json);
    }

    private sealed record DomainCollectedSections(
        IReadOnlyList<ReportTableSection> Sections,
        IReadOnlyList<ReportChartModel> Charts,
        int DsrRowCount,
        int ConsentPurposeCount,
        int RetentionPolicyCount,
        int DataInventoryCount
    );

    private async Task<DomainCollectedSections> CollectDomainSectionsAsync(
        ComplianceReport report,
        ComplianceReportExportRedactionHelper.ProjectedComplianceReport projected,
        bool isAr,
        int maxRows,
        CancellationToken ct
    )
    {
        var sections = new List<ReportTableSection>();
        var charts = new List<ReportChartModel>();
        var dsrCount = 0;
        var consentCount = 0;
        var retentionCount = 0;
        var inventoryCount = 0;

        var reportTypeNorm = report.ReportType?.Trim().ToUpperInvariant() ?? string.Empty;
        var includeAll =
            reportTypeNorm is "" or "COMPLIANCESUMMARY" or "GDPR_OVERVIEW"
            || (
                !reportTypeNorm.Contains("DSR", StringComparison.Ordinal)
                && !reportTypeNorm.Contains("CONSENT", StringComparison.Ordinal)
                && !reportTypeNorm.Contains("RETENTION", StringComparison.Ordinal)
                && !reportTypeNorm.Contains("INVENTORY", StringComparison.Ordinal)
            );

        // If Regulation was redacted via FLS, do NOT include RegulationProfileId filter or regulation labels
        // that could leak the restricted regulation code through row contents.
        var regulationRedacted =
            projected.Regulation is null && report.RegulationProfile is not null;

        if (
            dsrRepo is not null
            && (includeAll || reportTypeNorm.Contains("DSR", StringComparison.Ordinal))
        )
        {
            var dsrRows = await dsrRepo.GetReportRowsAsync(
                report.TenantId,
                projected.PeriodStart.HasValue ? report.PeriodStart : null,
                projected.PeriodEnd.HasValue ? report.PeriodEnd : null,
                regulationRedacted ? null : report.RegulationProfileId,
                maxRows,
                ct
            );
            dsrCount = dsrRows.Count;

            var tableRows = dsrRows
                .Select(d =>
                    (IReadOnlyDictionary<string, string?>)
                        new Dictionary<string, string?>
                        {
                            ["dsrId"] = idEncryption is not null
                                ? idEncryption.Encrypt(d.Id)
                                : d.Id.ToString("N"),
                            ["subjectEmail"] = d.SubjectEmail,
                            ["requestType"] = d.RequestType.ToString(),
                            ["status"] = d.Status.ToString(),
                            ["regulation"] = regulationRedacted
                                ? ComplianceReportExportRedactionHelper.RedactedPlaceholder
                                : d.RegulationCode,
                            ["deadlineUtc"] = d.Deadline.ToString(
                                "yyyy-MM-dd",
                                CultureInfo.InvariantCulture
                            ),
                            ["createdUtc"] = d.CreatedAt.ToString(
                                "yyyy-MM-dd",
                                CultureInfo.InvariantCulture
                            ),
                        }
                )
                .ToList();

            sections.Add(
                new ReportTableSection(
                    Title: isAr
                        ? "سجل طلبات أصحاب البيانات (DSR)"
                        : "Data Subject Request Activity",
                    Columns:
                    [
                        new(
                            "dsrId",
                            "DSR ID",
                            "معرف الطلب",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.2f
                        ),
                        new(
                            "subjectEmail",
                            "Subject Email",
                            "البريد الإلكتروني",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.7f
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
                        new(
                            "createdUtc",
                            "Created (UTC)",
                            "تاريخ الإنشاء",
                            ReportColumnKind.Date,
                            RelativeWidth: 1.0f
                        ),
                    ],
                    Rows: tableRows,
                    EmptyMessage: isAr
                        ? "لا توجد طلبات DSR في هذه الفترة."
                        : "No DSR records in period."
                )
            );

            if (dsrRows.Count > 0)
            {
                charts.Add(
                    new ReportChartModel(
                        isAr ? "توزيع حالات طلبات DSR" : "DSR Status Distribution",
                        ReportChartKind.HorizontalBar,
                        dsrRows
                            .GroupBy(d => d.Status.ToString())
                            .Select(
                                (g, idx) =>
                                    new ReportChartPoint(
                                        g.Key,
                                        g.Count(),
                                        ColorHex: NexusDocumentPalette.CvdChartPalette[
                                            idx % NexusDocumentPalette.CvdChartPalette.Count
                                        ]
                                    )
                            )
                            .ToList(),
                        isAr ? "عدد الطلبات حسب الحالة" : "Request count by workflow status",
                        ValueFormat: "N0"
                    )
                );
            }
        }

        if (
            snapshotRepo is not null
            && (includeAll || reportTypeNorm.Contains("CONSENT", StringComparison.Ordinal))
        )
        {
            var purposeSummaries = await snapshotRepo.GetPurposeSummaryAsync(
                report.TenantId,
                maxRows,
                ct
            );
            consentCount = purposeSummaries.Count;

            sections.Add(
                new ReportTableSection(
                    Title: isAr ? "تدقيق سجلات الموافقة" : "Consent Audit Summary",
                    Columns:
                    [
                        new(
                            "purposeKey",
                            "Purpose Key",
                            "مفتاح الغرض",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.3f
                        ),
                        new(
                            "purposeName",
                            "Purpose Name",
                            "اسم الغرض",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.7f
                        ),
                        new(
                            "granted",
                            "Granted",
                            "ممنوحة",
                            ReportColumnKind.Number,
                            RelativeWidth: 0.9f,
                            AlignRight: true
                        ),
                        new(
                            "withdrawn",
                            "Withdrawn",
                            "مسحوبة",
                            ReportColumnKind.Number,
                            RelativeWidth: 0.9f,
                            AlignRight: true
                        ),
                        new(
                            "reConsent",
                            "Requires Re-Consent",
                            "إعادة موافقة",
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
                                    ["granted"] = p.GrantedCount.ToString(
                                        CultureInfo.InvariantCulture
                                    ),
                                    ["withdrawn"] = p.WithdrawnCount.ToString(
                                        CultureInfo.InvariantCulture
                                    ),
                                    ["reConsent"] = p.RequiresReConsentCount.ToString(
                                        CultureInfo.InvariantCulture
                                    ),
                                }
                        )
                        .ToList(),
                    EmptyMessage: isAr ? "لا توجد موافقات مسجلة." : "No consent records found."
                )
            );
        }

        if (
            retentionPolicyRepo is not null
            && (includeAll || reportTypeNorm.Contains("RETENTION", StringComparison.Ordinal))
        )
        {
            var policies = await retentionPolicyRepo.GetForReportAsync(
                report.TenantId,
                maxRows,
                ct
            );
            retentionCount = policies.Count;

            sections.Add(
                new ReportTableSection(
                    Title: isAr ? "سياسات الاحتفاظ بالبيانات" : "Retention Policies & Schedule",
                    Columns:
                    [
                        new(
                            "name",
                            "Policy Name",
                            "اسم السياسة",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.7f
                        ),
                        new(
                            "category",
                            "Category",
                            "الفئة",
                            ReportColumnKind.StatusBadge,
                            RelativeWidth: 1.0f
                        ),
                        new(
                            "retentionDays",
                            "Retention (Days)",
                            "أيام الاحتفاظ",
                            ReportColumnKind.Number,
                            RelativeWidth: 0.9f,
                            AlignRight: true
                        ),
                        new(
                            "expiryAction",
                            "Expiry Action",
                            "إجراء الانتهاء",
                            ReportColumnKind.Text,
                            RelativeWidth: 0.9f
                        ),
                        new(
                            "isActive",
                            "Active",
                            "نشطة",
                            ReportColumnKind.StatusBadge,
                            RelativeWidth: 0.7f
                        ),
                    ],
                    Rows: policies
                        .Select(p =>
                            (IReadOnlyDictionary<string, string?>)
                                new Dictionary<string, string?>
                                {
                                    ["name"] = p.Name,
                                    ["category"] = p.Category.ToString(),
                                    ["retentionDays"] = p.RetentionDays.ToString(
                                        CultureInfo.InvariantCulture
                                    ),
                                    ["expiryAction"] = p.ExpiryAction,
                                    ["isActive"] = p.IsActive ? "Active" : "Inactive",
                                }
                        )
                        .ToList(),
                    EmptyMessage: isAr
                        ? "لا توجد سياسات احتفاظ."
                        : "No retention policies configured."
                )
            );

            if (retentionExecRepo is not null)
            {
                var executions = await retentionExecRepo.GetRecentForReportAsync(
                    report.TenantId,
                    projected.PeriodStart.HasValue ? report.PeriodStart : null,
                    projected.PeriodEnd.HasValue ? report.PeriodEnd : null,
                    maxRows,
                    ct
                );

                sections.Add(
                    new ReportTableSection(
                        Title: isAr ? "سجل تنفيذ الاحتفاظ" : "Retention Execution Runs",
                        Columns:
                        [
                            new(
                                "startedAt",
                                "Started (UTC)",
                                "وقت البدء",
                                ReportColumnKind.Date,
                                RelativeWidth: 1.2f
                            ),
                            new(
                                "processed",
                                "Processed",
                                "تم فحصها",
                                ReportColumnKind.Number,
                                RelativeWidth: 0.9f,
                                AlignRight: true
                            ),
                            new(
                                "anonymized",
                                "Anonymized",
                                "تم إخفاؤها",
                                ReportColumnKind.Number,
                                RelativeWidth: 0.9f,
                                AlignRight: true
                            ),
                            new(
                                "deleted",
                                "Deleted",
                                "تم حذفها",
                                ReportColumnKind.Number,
                                RelativeWidth: 0.9f,
                                AlignRight: true
                            ),
                            new(
                                "success",
                                "Succeeded",
                                "نجح",
                                ReportColumnKind.StatusBadge,
                                RelativeWidth: 0.8f
                            ),
                        ],
                        Rows: executions
                            .Select(e =>
                                (IReadOnlyDictionary<string, string?>)
                                    new Dictionary<string, string?>
                                    {
                                        ["startedAt"] = e.StartedAt.ToString(
                                            "yyyy-MM-dd HH:mm",
                                            CultureInfo.InvariantCulture
                                        ),
                                        ["processed"] = e.RecordsProcessed.ToString(
                                            CultureInfo.InvariantCulture
                                        ),
                                        ["anonymized"] = e.RecordsAnonymized.ToString(
                                            CultureInfo.InvariantCulture
                                        ),
                                        ["deleted"] = e.RecordsDeleted.ToString(
                                            CultureInfo.InvariantCulture
                                        ),
                                        ["success"] = e.IsSuccessful ? "Succeeded" : "Failed",
                                    }
                            )
                            .ToList(),
                        EmptyMessage: isAr
                            ? "لا توجد عمليات تنفيذ."
                            : "No retention executions in period."
                    )
                );
            }
        }

        if (
            dataInventoryRepo is not null
            && (includeAll || reportTypeNorm.Contains("INVENTORY", StringComparison.Ordinal))
        )
        {
            var (items, totalInventory) = await dataInventoryRepo.ListPagedAsync(
                new DataInventorySearchSpec(report.TenantId, null),
                page: 1,
                pageSize: Math.Clamp(maxRows, 1, 500),
                ct
            );
            inventoryCount = totalInventory;

            // Inventory permissions apply to the source cells in every output format.
            // Without a policy resolver the report may show counts, but no cell values.
            var inventoryFields = restrictedFieldsResolver is null
                ? null
                : await restrictedFieldsResolver.GetRestrictedFieldsAsync(
                    "compliance_data_inventory",
                    ct
                );
            string Cell(string field, string value) =>
                inventoryFields is null || inventoryFields.Contains(field)
                    ? ComplianceReportExportRedactionHelper.RedactedPlaceholder
                    : value;

            sections.Add(
                new ReportTableSection(
                    Title: isAr
                        ? "مخزون البيانات (المادة 30 RoPA)"
                        : "Data Inventory (GDPR Art. 30 RoPA)",
                    Columns:
                    [
                        new(
                            "module",
                            "Module",
                            "الوحدة",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.0f
                        ),
                        new(
                            "entity",
                            "Entity",
                            "الكيان",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.1f
                        ),
                        new("field", "Field", "الحقل", ReportColumnKind.Text, RelativeWidth: 1.1f),
                        new(
                            "category",
                            "Data Category",
                            "فئة البيانات",
                            ReportColumnKind.StatusBadge,
                            RelativeWidth: 0.9f
                        ),
                        new(
                            "legalBasis",
                            "Legal Basis",
                            "الأساس القانوني",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.1f
                        ),
                        new(
                            "flags",
                            "Erasure / Export",
                            "محو / تصدير",
                            ReportColumnKind.Text,
                            RelativeWidth: 1.0f
                        ),
                    ],
                    Rows: items
                        .Select(i =>
                            (IReadOnlyDictionary<string, string?>)
                                new Dictionary<string, string?>
                                {
                                    ["module"] = Cell(nameof(i.ModuleName), i.ModuleName),
                                    ["entity"] = Cell(nameof(i.EntityName), i.EntityName),
                                    ["field"] = Cell(nameof(i.FieldName), i.FieldName),
                                    ["category"] = Cell(nameof(i.DataCategory), i.DataCategory),
                                    ["legalBasis"] = Cell(nameof(i.LegalBasis), i.LegalBasis),
                                    ["flags"] =
                                        $"Erasure={Cell(nameof(i.IsAnonymizedOnErasure), i.IsAnonymizedOnErasure.ToString())};"
                                        + $"Export={Cell(nameof(i.IsIncludedInExport), i.IsIncludedInExport.ToString())}",
                                }
                        )
                        .ToList(),
                    EmptyMessage: isAr
                        ? "لا توجد عناصر في مخزون البيانات."
                        : "No data inventory entries found."
                )
            );
        }

        return new DomainCollectedSections(
            sections,
            charts,
            dsrCount,
            consentCount,
            retentionCount,
            inventoryCount
        );
    }

    private static ReportTableSection BuildMetadataSection(
        ComplianceReportExportRedactionHelper.ProjectedComplianceReport projected,
        bool isAr,
        string redacted
    )
    {
        var row = new Dictionary<string, string?>
        {
            ["reportId"] = projected.ReportId?.ToString() ?? redacted,
            ["reportType"] = projected.ReportType ?? redacted,
            ["title"] = projected.Title ?? redacted,
            ["regulation"] = projected.Regulation ?? redacted,
            ["periodStart"] = projected.PeriodStart?.ToString(
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture
            ) ?? redacted,
            ["periodEnd"] = projected.PeriodEnd?.ToString(
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture
            ) ?? redacted,
            ["generatedAt"] = projected.GeneratedAt?.ToString("O", CultureInfo.InvariantCulture)
                ?? redacted,
            ["exportedAt"] = projected.ExportedAt?.ToString("O", CultureInfo.InvariantCulture)
                ?? redacted,
            ["tenantId"] = projected.TenantId ?? redacted,
            ["status"] = projected.Status ?? redacted,
        };

        return new ReportTableSection(
            Title: isAr ? "بيانات تعريف التقرير" : "Report Metadata",
            Columns:
            [
                new("reportId", "Report ID", "معرف التقرير"),
                new("reportType", "Report Type", "نوع التقرير"),
                new("title", "Title", "العنوان"),
                new("regulation", "Regulation", "اللائحة"),
                new("periodStart", "Period Start", "بداية الفترة"),
                new("periodEnd", "Period End", "نهاية الفترة"),
                new("generatedAt", "Generated At", "تاريخ الإنشاء"),
                new("exportedAt", "Exported At", "تاريخ التصدير"),
                new("tenantId", "Tenant ID", "معرف المستأجر"),
                new("status", "Status", "الحالة"),
            ],
            Rows: [row]
        );
    }

    private static ReportTableSection BuildUnifiedCsvSection(
        ComplianceReportExportRedactionHelper.ProjectedComplianceReport projected,
        DomainCollectedSections domain,
        bool isAr,
        string redacted
    )
    {
        // Primary metadata row preserves all 10 FLS-redacted columns in CSV output,
        // followed by domain detail rows in a consistent CSV table.
        var rows = new List<IReadOnlyDictionary<string, string?>>
        {
            new Dictionary<string, string?>
            {
                ["recordSection"] = "REPORT_METADATA",
                ["reportId"] = projected.ReportId?.ToString() ?? redacted,
                ["reportType"] = projected.ReportType ?? redacted,
                ["title"] = projected.Title ?? redacted,
                ["regulation"] = projected.Regulation ?? redacted,
                ["periodStart"] = projected.PeriodStart?.ToString(
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture
                ) ?? redacted,
                ["periodEnd"] = projected.PeriodEnd?.ToString(
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture
                ) ?? redacted,
                ["generatedAt"] = projected.GeneratedAt?.ToString("O", CultureInfo.InvariantCulture)
                    ?? redacted,
                ["exportedAt"] = projected.ExportedAt?.ToString("O", CultureInfo.InvariantCulture)
                    ?? redacted,
                ["tenantId"] = projected.TenantId ?? redacted,
                ["status"] = projected.Status ?? redacted,
                ["detailSummary"] =
                    $"DSRs={domain.DsrRowCount};ConsentPurposes={domain.ConsentPurposeCount};RetentionPolicies={domain.RetentionPolicyCount};InventoryItems={domain.DataInventoryCount}",
            },
        };

        foreach (var section in domain.Sections)
        {
            foreach (var r in section.Rows)
            {
                var summary = string.Join(
                    " | ",
                    r.Where(kv => !string.IsNullOrEmpty(kv.Value))
                        .Select(kv => $"{kv.Key}={kv.Value}")
                );
                rows.Add(
                    new Dictionary<string, string?>
                    {
                        ["recordSection"] = section.Title,
                        ["reportId"] = projected.ReportId?.ToString() ?? redacted,
                        ["reportType"] = projected.ReportType ?? redacted,
                        ["title"] = projected.Title ?? redacted,
                        ["regulation"] = projected.Regulation ?? redacted,
                        ["periodStart"] = projected.PeriodStart?.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ) ?? redacted,
                        ["periodEnd"] = projected.PeriodEnd?.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ) ?? redacted,
                        ["generatedAt"] = projected.GeneratedAt?.ToString(
                            "O",
                            CultureInfo.InvariantCulture
                        ) ?? redacted,
                        ["exportedAt"] = projected.ExportedAt?.ToString(
                            "O",
                            CultureInfo.InvariantCulture
                        ) ?? redacted,
                        ["tenantId"] = projected.TenantId ?? redacted,
                        ["status"] = projected.Status ?? redacted,
                        ["detailSummary"] = summary,
                    }
                );
            }
        }

        return new ReportTableSection(
            Title: isAr ? "تصدير تقرير الامتثال" : "Compliance Report Export",
            Columns:
            [
                new("recordSection", "Section", "القسم"),
                new("reportId", "ReportId", "معرف التقرير"),
                new("reportType", "ReportType", "نوع التقرير"),
                new("title", "Title", "العنوان"),
                new("regulation", "Regulation", "اللائحة"),
                new("periodStart", "PeriodStart", "بداية الفترة"),
                new("periodEnd", "PeriodEnd", "نهاية الفترة"),
                new("generatedAt", "GeneratedAt", "تاريخ الإنشاء"),
                new("exportedAt", "ExportedAt", "تاريخ التصدير"),
                new("tenantId", "TenantId", "معرف المستأجر"),
                new("status", "Status", "الحالة"),
                new("detailSummary", "DetailSummary", "ملخص التفاصيل"),
            ],
            Rows: rows
        );
    }

    private static IReadOnlyList<ReportKpiCard> BuildKpis(
        ComplianceReportExportRedactionHelper.ProjectedComplianceReport projected,
        DomainCollectedSections domain,
        bool isAr,
        string redacted
    ) =>
        [
            new(
                isAr ? "حالة التقرير" : "Report Status",
                projected.Status ?? redacted,
                projected.Regulation ?? redacted,
                NexusDocumentPalette.SuccessHex,
                true
            ),
            new(
                isAr ? "طلبات أصحاب البيانات" : "DSR Records",
                domain.DsrRowCount.ToString("N0", CultureInfo.InvariantCulture),
                isAr ? "في نطاق التقرير" : "In report period",
                NexusDocumentPalette.InfoHex,
                true
            ),
            new(
                isAr ? "أغراض الموافقة" : "Consent Purposes",
                domain.ConsentPurposeCount.ToString("N0", CultureInfo.InvariantCulture),
                isAr ? "نطاق الموافقات" : "Active consent scopes",
                NexusDocumentPalette.LightAccentTextHex,
                true
            ),
            new(
                isAr ? "الاحتفاظ ومخزون البيانات" : "Policies & Inventory",
                $"{domain.RetentionPolicyCount:N0} / {domain.DataInventoryCount:N0}",
                isAr ? "سياسات / حقول RoPA" : "Retention policies / RoPA fields",
                NexusDocumentPalette.WarningHex,
                true
            ),
        ];

    public Task<ComplianceReport?> FindReportByIdAsync(
        Guid reportId,
        CancellationToken ct = default
    ) => reportRepo.GetByIdAsync(reportId, ct);
}
