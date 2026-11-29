using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.DTOs;

namespace Identity.Application.Queries.Audit;

/// <summary>
/// Streams audit log list items matching the filter criteria using AstraFlow.Mediator.
/// <see cref="IStreamRequest{TResponse}"/>.
///
/// <para>
/// Unlike <see cref="GetAuditLogsQuery"/> (which paginates), this query yields
/// <see cref="AuditLogListResponse"/> items one by one via an <see cref="IAsyncEnumerable{T}"/>.
/// Use for:
/// <list type="bullet">
///   <item>Exporting large audit logs without buffering into memory</item>
///   <item>Real-time streaming to SSE (Server-Sent Events) endpoints</item>
///   <item>ETL pipelines that process entries as they arrive</item>
/// </list>
/// </para>
/// </summary>
public sealed record StreamAuditLogsQuery(
    string? EventType = null,
    string? Username = null,
    string? EntityType = null,
    string? Search = null,
    string? CorrelationId = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    bool? IsSuccess = null
) : IStreamQuery<AuditLogListResponse>, IRequireFeature // Complies with BE-005: IQuery
{
    /// <summary>Gets the feature flag name required to execute this query.</summary>
    public string RequiredFeatureName => "Identity.Audit.Enabled";
}
