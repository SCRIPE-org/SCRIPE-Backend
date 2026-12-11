using Core.Application.Common;
using Core.Application.Documents;
using CustomFields.Application.Abstractions;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Infrastructure.Reporting;

/// <summary>
/// Sovereign CustomFields dataset provider for <c>custom-fields.definitions</c>,
/// delegating registry validation, row caps, and per-entity-type Tier-1 FLS filtering
/// to <see cref="ICustomFieldDefinitionsReportDatasetBuilder"/>.
/// </summary>
public sealed class CustomFieldDefinitionsReportDatasetProvider : IReportDatasetProvider
{
    public const string ReportKeyValue = "custom-fields.definitions";

    private readonly ICustomFieldDefinitionsReportDatasetBuilder _datasetBuilder;

    public CustomFieldDefinitionsReportDatasetProvider(
        ICustomFieldDefinitionsReportDatasetBuilder datasetBuilder
    )
    {
        ArgumentNullException.ThrowIfNull(datasetBuilder);
        _datasetBuilder = datasetBuilder;
    }

    /// <inheritdoc />
    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: ReportKeyValue,
            OwningModule: "CustomFields",
            TitleEn: "Custom Field Definitions Report",
            TitleAr: "تقرير تعريفات الحقول المخصصة",
            DescriptionEn: "Tenant-scoped custom field schema definitions across registered entity types with per-entity-type Tier-1 FLS redaction.",
            DescriptionAr: "تعريفات الحقول المخصصة عبر أنواع الكيانات المسجلة مع تطبيق قيود الحقول على مستوى الكيان.",
            ArtifactClass: DocumentArtifactClass.StructuredDataExport,
            RequiredFeature: "CustomFields.Enabled",
            RequiredPermission: "custom-fields.export",
            SupportedFormats:
            [
                CoreDocumentFormat.Xlsx,
                CoreDocumentFormat.Pdf,
                CoreDocumentFormat.Csv,
            ],
            DefaultOrientation: DocumentOrientation.Landscape,
            EstimatedMaxSyncRows: 10_000
        );

    /// <inheritdoc />
    public Task<Result<ReportDocumentModel>> BuildDatasetAsync(
        ReportExecutionContext context,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        string? entityTypeKey = null;
        if (
            context.Filters is not null
            && context.Filters.TryGetValue("entityTypeKey", out var raw)
            && !string.IsNullOrWhiteSpace(raw)
        )
        {
            entityTypeKey = raw.Trim();
        }

        return _datasetBuilder.BuildDefinitionsDatasetAsync(
            entityTypeKey,
            context.Locale,
            context.RequestedFormat,
            ct
        );
    }
}
