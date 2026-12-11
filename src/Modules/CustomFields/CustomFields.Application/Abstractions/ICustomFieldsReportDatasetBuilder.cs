using Core.Application.Common;
using Core.Application.Documents;

namespace CustomFields.Application.Abstractions;

/// <summary>
/// Application-layer port implemented in <c>CustomFields.Application</c> and consumed by
/// <c>CustomFields.Infrastructure/Reporting/</c> providers to build FLS-redacted, sensitivity-gated
/// report datasets without duplicating query logic.
/// </summary>
public interface ICustomFieldDefinitionsReportDatasetBuilder
{
    Task<Result<ReportDocumentModel>> BuildDefinitionsDatasetAsync(
        string? entityTypeKey,
        string locale,
        DocumentFormat format,
        CancellationToken ct = default
    );
}

/// <summary>
/// Application-layer port for custom-field stored value report datasets.
/// </summary>
public interface ICustomFieldValuesReportDatasetBuilder
{
    Task<Result<ReportDocumentModel>> BuildValuesDatasetAsync(
        string entityTypeKey,
        string locale,
        DocumentFormat format,
        CancellationToken ct = default
    );
}

/// <summary>
/// One (owner record, field) row of a value export — every field already rendered as plain,
/// formula-safe display text before reaching DataTransfer rendering.
/// </summary>
public sealed record CustomFieldValueExportRow(
    string EntityTypeKey,
    string RecordLabel,
    string RecordId,
    string FieldKey,
    string FieldId,
    string LabelEn,
    string? LabelAr,
    string ValueType,
    string Sensitivity,
    string Value
);
