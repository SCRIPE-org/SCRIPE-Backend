using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using AstraFlow.Mediator;
using Core.Domain.Entities;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Get paginated audit logs with filtering.
/// </summary>
public sealed record GetAuditLogsQuery(
    int Page = 1,
    int PageSize = 20,
    string? EventType = null,
    string? Username = null,
    string? EntityType = null,
    string? Search = null,
    string? CorrelationId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    bool? IsSuccess = null
) : IRequest<Result<PagedResult<AuditLogListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.Audit.Enabled";
}

/// <summary>
/// Get a single audit log entry with full detail (old/new values).
/// </summary>
public sealed record GetAuditLogDetailQuery(Guid Id) : IRequest<Result<AuditLogDetailResponse>>;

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
) : IRequest<Result<ExportResult>>, IRequireFeature
{
    public string RequiredFeatureName => "Identity.Audit.Export.Enabled";
}
