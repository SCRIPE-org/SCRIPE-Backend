using Core.Application.Abstractions;
using Core.Application.Common;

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
    bool? IsSuccess = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<AuditLogListResponse>>>, IRequireFeature
{
    /// <summary>Gets the feature flag name required to execute this query.</summary>
    public string RequiredFeatureName => "Identity.Audit.Enabled";
}
