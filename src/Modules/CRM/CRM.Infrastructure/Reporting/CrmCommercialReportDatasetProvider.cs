using System.Globalization;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using CRM.Application.DTOs.Reports;
using CRM.Application.Queries.Reports;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CRM.Infrastructure.Reporting;

/// <summary>
/// Sovereign CRM dataset provider for <c>crm.commercial-pipeline</c>, delegating all D4/B BoundGrant,
/// Pipeline ACL, FLS monetary masking, and multi-currency FX aggregation to <see cref="GetPipelineReportQuery"/>.
/// </summary>
public sealed partial class CrmCommercialReportDatasetProvider : IReportDatasetProvider
{
    public const string ReportKeyValue = "crm.commercial-pipeline";

    private readonly ISender _sender;
    private readonly ICurrentUser _currentUser;

    public CrmCommercialReportDatasetProvider(ISender sender, ICurrentUser currentUser)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(currentUser);
        _sender = sender;
        _currentUser = currentUser;
    }

    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: ReportKeyValue,
            OwningModule: "CRM",
            TitleEn: "CRM Commercial Pipeline & Funnel Executive Report",
            TitleAr: "التقرير التنفيذي لمسار الصفقات وقمع المبيعات",
            DescriptionEn: "Multi-currency isolated pipeline valuation, stage-weighted forecast, win/loss velocity, lead conversion funnel, and touchpoint telemetry.",
            DescriptionAr: "تقييم مسار الصفقات المعزول حسب العملة، والتوقعات المرجحة حسب المرحلة، وسرعة الفوز والخسارة، وقمع تحويل العملاء المحتملين.",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            RequiredFeature: "CRM.Enabled",
            RequiredPermission: "crm.reports.export",
            SupportedFormats:
            [
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Csv,
            ],
            DefaultOrientation: DocumentOrientation.Portrait,
            EstimatedMaxSyncRows: 500
        );

    public async Task<Result<ReportDocumentModel>> BuildDatasetAsync(
        ReportExecutionContext context,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        var isAr =
            !string.IsNullOrWhiteSpace(context.Locale)
            && context.Locale.Trim().StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        var requestedCurrency = ResolveRequestedCurrency(context.Filters);
        var queryResult = await _sender.Send(
            new GetPipelineReportQuery(CurrencyCode: requestedCurrency),
            ct
        );
        if (queryResult.IsFailure)
            return Result.Failure<ReportDocumentModel>(queryResult.Error);

        var report = queryResult.Value;
        var periodFrom = context.FromUtc
            ?? TryParseFilterDate(context.Filters, "fromUtc", "dateFrom");
        var periodTo = context.ToUtc ?? TryParseFilterDate(context.Filters, "toUtc", "dateTo");
        var pipelineName =
            isAr && !string.IsNullOrWhiteSpace(report.PipelineNameAr)
                ? report.PipelineNameAr!
                : report.PipelineNameEn;
        var primaryBucket = report.CurrencyBreakdowns.FirstOrDefault();
        var primaryCurrency = primaryBucket?.CurrencyCode ?? requestedCurrency ?? "SAR";

        var useFormattedText = context.RequestedFormat == CoreDocumentFormat.Pdf;
        var sections = context.RequestedFormat is CoreDocumentFormat.Csv or CoreDocumentFormat.Tsv
            ? new[] { BuildUnifiedCsvSection(report, isAr, useFormattedText) }
            : new[]
            {
                BuildCurrencySummarySection(report, isAr, useFormattedText),
                BuildStagesSection(report, isAr, useFormattedText),
                BuildFunnelAndTelemetrySection(report, isAr),
            };

        var actorDisplay = !string.IsNullOrWhiteSpace(_currentUser.Username)
            ? _currentUser.Username
            : _currentUser.GetClaim("email");

        return Result.Success(
            new ReportDocumentModel(
                ReportKey: Descriptor.ReportKey,
                ArtifactClass: Descriptor.ArtifactClass,
                Title: isAr ? Descriptor.TitleAr : Descriptor.TitleEn,
                GeneratedAtUtc: report.GeneratedAtUtc,
                Subtitle: isAr
                    ? $"{pipelineName} • {(report.IsAmountMasked ? "المبالغ المالية مقيدة (FLS)" : "عزل صارم للعملات")}"
                    : $"{pipelineName} • {(report.IsAmountMasked ? "Monetary Amounts Masked (FLS)" : "Strict Currency Isolation")}",
                CategoryBadge: isAr ? "تنفيذي • CRM" : "EXECUTIVE • CRM",
                ScopeBadgeLabel: ResolveScopeLabel(context, isAr),
                GeneratedByDisplay: actorDisplay,
                PeriodFromUtc: periodFrom,
                PeriodToUtc: periodTo,
                TimeZoneId: context.TimeZoneId,
                AppliedFilters: BuildAppliedFilters(
                    context,
                    requestedCurrency,
                    periodFrom,
                    periodTo,
                    isAr
                ),
                KpiCards: BuildKpiCards(report, primaryBucket, primaryCurrency, isAr),
                Charts: BuildCharts(report, primaryBucket, primaryCurrency, isAr),
                Sections: sections,
                Footnotes: BuildFootnotes(report, requestedCurrency, isAr),
                Orientation: context.Orientation ?? Descriptor.DefaultOrientation
            )
        );
    }

    private string ResolveScopeLabel(ReportExecutionContext context, bool isAr)
    {
        if (isAr)
        {
            if (!string.IsNullOrWhiteSpace(context.ScopeSummaryAr))
                return context.ScopeSummaryAr;
            return _currentUser.IsSystemProtectedAdmin ? "كافة سجلات المستأجر" : "نطاق CRM المحدد";
        }
        if (!string.IsNullOrWhiteSpace(context.ScopeSummaryEn))
            return context.ScopeSummaryEn;
        return _currentUser.IsSystemProtectedAdmin ? "All Tenant Records" : "Scoped CRM Access";
    }

    private static IReadOnlyList<ReportKpiCard> BuildKpiCards(
        PipelineReportDto report,
        CurrencyPipelineBreakdownDto? primary,
        string currency,
        bool isAr
    )
    {
        var openVal = report.IsAmountMasked
            ? (isAr ? "مقيد (FLS)" : "Restricted (FLS)")
            : $"{currency} {(primary?.TotalOpenAmount ?? 0m):N0}";
        var openDelta = report.IsAmountMasked
            ? $"{primary?.OpenDealsCount ?? 0} {(isAr ? "صفقة مفتوحة" : "open deals")}"
            : $"{(isAr ? "المرجح" : "Weighted")}: {currency} {(primary?.TotalWeightedAmount ?? 0m):N0} • {primary?.OpenDealsCount ?? 0} {(isAr ? "صفقة" : "deals")}";

        return
        [
            new(
                isAr ? $"مسار الصفقات ({currency})" : $"Open Pipeline ({currency})",
                openVal,
                openDelta,
                NexusDocumentPalette.InfoHex,
                true,
                report.IsAmountMasked
            ),
            new(
                isAr ? "معدل الفوز التجاري" : "Commercial Win Rate",
                $"{report.WinLoss.WinRatePercent:F1}%",
                isAr
                    ? $"{report.WinLoss.WonCount} رابحة / {report.WinLoss.LostCount} خاسرة • {report.WinLoss.AverageDealCycleDays:F1} ي"
                    : $"{report.WinLoss.WonCount} Won / {report.WinLoss.LostCount} Lost • {report.WinLoss.AverageDealCycleDays:F1}d avg",
                NexusDocumentPalette.SuccessHex,
                report.WinLoss.WinRatePercent >= 50m
            ),
            new(
                isAr ? "معدل تحويل العملاء" : "Lead Conversion Rate",
                $"{report.LeadFunnel.ConversionRatePercent:F1}%",
                isAr
                    ? $"{report.LeadFunnel.TotalLeads:N0} إجمالي • {report.LeadFunnel.QualificationRatePercent:F1}% مؤهل"
                    : $"{report.LeadFunnel.TotalLeads:N0} leads • {report.LeadFunnel.QualificationRatePercent:F1}% qualified",
                NexusDocumentPalette.LightAccentTextHex,
                report.LeadFunnel.ConversionRatePercent > 0m
            ),
            new(
                isAr ? "الأنشطة والمتابعات" : "Activities & Follow-Ups",
                $"{report.Activities.TotalActivitiesCount:N0}",
                isAr
                    ? $"{report.Activities.FollowUpsScheduledCount} متابعة • {report.Activities.CommunicationsSentCount} مراسلة"
                    : $"{report.Activities.FollowUpsScheduledCount} follow-ups • {report.Activities.CommunicationsSentCount} outbound",
                NexusDocumentPalette.WarningHex,
                true
            ),
        ];
    }

    private static IReadOnlyList<ReportChartModel> BuildCharts(
        PipelineReportDto report,
        CurrencyPipelineBreakdownDto? primary,
        string currency,
        bool isAr
    )
    {
        var charts = new List<ReportChartModel>();
        if (primary is { Stages.Count: > 0 })
        {
            var stagePoints = primary
                .Stages.Select(s => new ReportChartPoint(
                    isAr && !string.IsNullOrWhiteSpace(s.LabelAr) ? s.LabelAr! : s.LabelEn,
                    report.IsAmountMasked ? s.DealCount : (double)s.TotalAmount
                ))
                .ToList();

            charts.Add(
                new ReportChartModel(
                    isAr
                        ? $"توزيع مراحل المسار ({currency})"
                        : $"Pipeline Stage Breakdown ({currency})",
                    ReportChartKind.HorizontalBar,
                    stagePoints,
                    report.IsAmountMasked
                        ? (
                            isAr
                                ? "عدد الصفقات حسب المرحلة (المبالغ مقيدة)"
                                : "Deal count by stage (amounts restricted by FLS)"
                        )
                        : (
                            isAr
                                ? $"القيمة المفتوحة ({currency}) عبر المراحل"
                                : $"Open stage value ({currency}) across stages"
                        ),
                    ValueFormat: "N0"
                )
            );
        }

        var f = report.LeadFunnel;
        charts.Add(
            new ReportChartModel(
                isAr
                    ? "قمع تأهيل وتحويل العملاء المحتملين"
                    : "Lead Qualification & Conversion Funnel",
                ReportChartKind.Bar,
                [
                    new(
                        isAr ? "جديد" : "New",
                        f.NewCount,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[0]
                    ),
                    new(
                        isAr ? "متابعة" : "Working",
                        f.WorkingCount,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[2]
                    ),
                    new(
                        isAr ? "مؤهل" : "Qualified",
                        f.QualifiedCount,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[3]
                    ),
                    new(
                        isAr ? "محول" : "Converted",
                        f.ConvertedCount,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[1]
                    ),
                    new(
                        isAr ? "مستبعد" : "Disqualified",
                        f.DisqualifiedCount,
                        ColorHex: NexusDocumentPalette.CvdChartPalette[4]
                    ),
                ],
                isAr
                    ? "التدرج عبر مراحل قمع المبيعات"
                    : "Lead progression across qualification stages",
                ValueFormat: "N0"
            )
        );
        return charts;
    }
}
