using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Export audit logs in multiple formats (csv, excel, pdf) with analytics.
/// Returns ExportResult with byte data, content type, and filename.
/// Max 10,000 rows for data, includes computed analytics for charts.
/// </summary>
public sealed record ExportAuditLogsQuery(
    string Format = "csv",
    string? EventType = null,
    string? Username = null,
    string? EntityType = null,
    string? Search = null,
    string? CorrelationId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    bool? IsSuccess = null
) : IQuery<Result<ExportResult>>, IRequireFeature
{
    /// <summary>Gets the feature flag name required to execute this query.</summary>
    public string RequiredFeatureName => "Identity.Audit.Export.Enabled";
}
