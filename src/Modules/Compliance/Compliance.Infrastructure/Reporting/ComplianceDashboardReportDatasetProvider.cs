using Compliance.Application.Services;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace Compliance.Infrastructure.Reporting;

/// <summary>
/// Sovereign Compliance dataset provider for <c>compliance.dashboard</c>, aggregating DSR SLA
/// telemetry, consent opt-in rates, and regulatory framework coverage via server-side projection.
/// </summary>
public sealed class ComplianceDashboardReportDatasetProvider(
    ComplianceDashboardDatasetBuilder datasetBuilder,
    ICurrentUser currentUser
) : IReportDatasetProvider
{
    public const string ReportKeyValue = "compliance.dashboard";

    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: ReportKeyValue,
            OwningModule: "Compliance",
            TitleEn: "Compliance Posture & Governance Dashboard Report",
            TitleAr: "تقرير لوحة الامتثال والحوكمة",
            DescriptionEn: "Executive compliance dashboard metrics including open/overdue DSRs, SLA compliance rate, consent opt-in rates, and regulatory framework coverage.",
            DescriptionAr: "مقاييس لوحة الامتثال التنفيذية بما في ذلك طلبات أصحاب البيانات والالتزام باتفاقية مستوى الخدمة ومعدلات الموافقة والأطر التنظيمية.",
            ArtifactClass: DocumentArtifactClass.ExecutiveReport,
            RequiredFeature: "Compliance.Enabled",
            RequiredPermission: "compliance_dashboard.export",
            SupportedFormats:
            [
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Csv,
                CoreDocumentFormat.Json,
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

        Guid? scopedTenantId = context.TenantId == Guid.Empty ? null : context.TenantId;
        var actorDisplay = !string.IsNullOrWhiteSpace(currentUser.Username)
            ? currentUser.Username
            : currentUser.GetClaim("email");

        var model = await datasetBuilder.BuildModelAsync(
            scopedTenantId: scopedTenantId,
            locale: context.Locale,
            periodFromUtc: context.FromUtc,
            periodToUtc: context.ToUtc,
            requestedFormat: context.RequestedFormat,
            orientation: context.Orientation,
            generatedByDisplay: actorDisplay,
            scopeSummaryEn: context.ScopeSummaryEn,
            scopeSummaryAr: context.ScopeSummaryAr,
            maxRows: context.MaxRows,
            ct: ct
        );

        return Result.Success(model);
    }
}
