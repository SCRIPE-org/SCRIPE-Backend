using Academy.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;

namespace Academy.Application.Queries;

/// <summary>
/// Governed Academy fees &amp; receivables export query across all pages without truncation,
/// rendered synchronously via <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed record ExportAcademyFeesReceivablesQuery(
    Guid? BranchId = null,
    Guid? ProgramId = null,
    Guid? OfferingId = null,
    Guid? PayerContactId = null,
    string? BillingStatus = null,
    bool? OverdueOnly = null,
    string? CurrencyCode = null,
    string Locale = "en",
    DocumentFormat Format = DocumentFormat.Csv
) : IQuery<Result<GeneratedDocumentFile>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

/// <summary>
/// Handles <see cref="ExportAcademyFeesReceivablesQuery"/> by delegating dataset construction
/// to <see cref="IAcademyFeesReceivableReportDatasetBuilder"/> and rendering via <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed class ExportAcademyFeesReceivablesQueryHandler(
    IAcademyFeesReceivableReportDatasetBuilder datasetBuilder,
    IDocumentGenerationService documentGeneration,
    ICurrentUser currentUser
) : IRequestHandler<ExportAcademyFeesReceivablesQuery, Result<GeneratedDocumentFile>>
{
    public async Task<Result<GeneratedDocumentFile>> Handle(
        ExportAcademyFeesReceivablesQuery request,
        CancellationToken ct
    )
    {
        var datasetResult = await datasetBuilder.BuildAsync(
            request.BranchId,
            request.ProgramId,
            request.OfferingId,
            request.PayerContactId,
            request.BillingStatus,
            request.OverdueOnly,
            request.CurrencyCode,
            request.Locale,
            request.Format,
            ct
        );
        if (datasetResult.IsFailure)
            return Result.Failure<GeneratedDocumentFile>(datasetResult.Error);

        var ext = request.Format switch
        {
            DocumentFormat.Pdf => "pdf",
            DocumentFormat.Xlsx => "xlsx",
            _ => "csv",
        };
        var fileName = $"academy_fees_receivables_{DateTime.UtcNow:yyyyMMdd_HHmmss}.{ext}";

        return await documentGeneration.GenerateReportDocumentAsync(
            new ReportDocumentRequest(
                TenantId: currentUser.EffectiveTenantId ?? currentUser.TenantId ?? Guid.Empty,
                Locale: request.Locale,
                Model: datasetResult.Value,
                Format: request.Format,
                FileNameOverride: fileName,
                PreferTenantBranding: true
            ),
            ct
        );
    }
}
