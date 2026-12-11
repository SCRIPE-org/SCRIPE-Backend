using Academy.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Documents;

namespace Academy.Application.Queries;

/// <summary>
/// Governed Academy operational export query (athletes, enrollments, groups, trials)
/// rendered synchronously via <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed record ExportAcademyOperationalReportQuery(
    string Dataset,
    Guid? BranchId = null,
    Guid? ProgramId = null,
    Guid? SeasonId = null,
    string Locale = "en",
    DocumentFormat Format = DocumentFormat.Csv
) : IQuery<Result<GeneratedDocumentFile>>, IRequireFeature
{
    public string RequiredFeatureName => "Academy.Enabled";
}

/// <summary>
/// Handles <see cref="ExportAcademyOperationalReportQuery"/> by delegating dataset construction
/// to <see cref="IAcademyOperationalReportDatasetBuilder"/> and rendering via <see cref="IDocumentGenerationService"/>.
/// </summary>
public sealed class ExportAcademyOperationalReportQueryHandler(
    IAcademyOperationalReportDatasetBuilder datasetBuilder,
    IDocumentGenerationService documentGeneration,
    ICurrentUser currentUser
) : IRequestHandler<ExportAcademyOperationalReportQuery, Result<GeneratedDocumentFile>>
{
    public async Task<Result<GeneratedDocumentFile>> Handle(
        ExportAcademyOperationalReportQuery request,
        CancellationToken ct
    )
    {
        var datasetResult = await datasetBuilder.BuildAsync(
            request.Dataset,
            request.BranchId,
            request.ProgramId,
            request.SeasonId,
            request.Locale,
            request.Format,
            ct
        );
        if (datasetResult.IsFailure)
            return Result.Failure<GeneratedDocumentFile>(datasetResult.Error);

        var normalizedDataset = string.IsNullOrWhiteSpace(request.Dataset)
            ? "export"
            : request.Dataset.Trim().ToLowerInvariant();
        var ext = request.Format switch
        {
            DocumentFormat.Pdf => "pdf",
            DocumentFormat.Xlsx => "xlsx",
            _ => "csv",
        };
        var fileName =
            $"academy_{normalizedDataset}_export_{DateTime.UtcNow:yyyyMMdd_HHmmss}.{ext}";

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
