using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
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
) : IQuery<PagedResult<AuditLogListResponse>>;

/// <summary>
/// Get a single audit log entry with full detail (old/new values).
/// </summary>
public sealed record GetAuditLogDetailQuery(Guid Id) : IQuery<AuditLogDetailResponse>;

/// <summary>
/// Export audit logs to CSV with the same filters as GetAuditLogsQuery.
/// Returns raw CSV bytes for file download. Max 10,000 rows.
/// </summary>
public sealed record ExportAuditLogsQuery(
    string? EventType = null,
    string? Username = null,
    string? EntityType = null,
    string? Search = null,
    string? CorrelationId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    bool? IsSuccess = null
) : IQuery<byte[]>;
