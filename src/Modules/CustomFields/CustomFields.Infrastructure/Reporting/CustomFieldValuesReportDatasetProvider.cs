using Core.Application.Common;
using Core.Application.Documents;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CoreDocumentFormat = Core.Application.Documents.DocumentFormat;

namespace CustomFields.Infrastructure.Reporting;

/// <summary>
/// Sovereign CustomFields dataset provider for <c>custom-fields.values</c>,
/// delegating owner-resource permission gates, scoped lookup enumeration, dual-write cutover,
/// Tier-1 FLS omission, and <c>FieldSensitivity</c> masking to
/// <see cref="ICustomFieldValuesReportDatasetBuilder"/>.
/// </summary>
public sealed class CustomFieldValuesReportDatasetProvider : IReportDatasetProvider
{
    public const string ReportKeyValue = "custom-fields.values";

    private readonly ICustomFieldValuesReportDatasetBuilder _datasetBuilder;
    private readonly ILocalizer _l;

    public CustomFieldValuesReportDatasetProvider(
        ICustomFieldValuesReportDatasetBuilder datasetBuilder,
        ILocalizer localizer
    )
    {
        ArgumentNullException.ThrowIfNull(datasetBuilder);
        ArgumentNullException.ThrowIfNull(localizer);
        _datasetBuilder = datasetBuilder;
        _l = localizer;
    }

    /// <inheritdoc />
    public ReportDescriptor Descriptor { get; } =
        new(
            ReportKey: ReportKeyValue,
            OwningModule: "CustomFields",
            TitleEn: "Custom Field Values Report",
            TitleAr: "تقرير قيم الحقول المخصصة",
            DescriptionEn: "Long-format stored custom field values for a registered entity type with per-record scope, Tier-1 FLS, and sensitive-field masking.",
            DescriptionAr: "قيم الحقول المخصصة المخزنة لكيان مسجل مع تطبيق نطاق السجلات وتقييد الحقول الحساسة.",
            ArtifactClass: DocumentArtifactClass.StructuredDataExport,
            RequiredFeature: "CustomFields.Enabled",
            RequiredPermission: "custom-fields.view",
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

        if (string.IsNullOrWhiteSpace(entityTypeKey))
        {
            return Task.FromResult(
                Result.Failure<ReportDocumentModel>(
                    Error.Validation(ErrorCodes.Required, _l["customFields.entityTypeRequired"])
                )
            );
        }

        return _datasetBuilder.BuildValuesDatasetAsync(
            entityTypeKey,
            context.Locale,
            context.RequestedFormat,
            ct
        );
    }
}
