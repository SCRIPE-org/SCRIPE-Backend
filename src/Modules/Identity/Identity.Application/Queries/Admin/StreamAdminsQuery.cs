using Core.Application.Abstractions;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.Queries.Admin;

/// <summary>
/// Streams admin list items matching the filter criteria using AstraFlow.Mediator.
/// <see cref="IStreamQuery{TResponse}"/>.
///
/// <para>
/// Unlike <see cref="GetAdminsQuery"/> (which paginates), this query yields
/// <see cref="AdminListResponse"/> items one by one via an <see cref="IAsyncEnumerable{T}"/>.
/// Use for:
/// <list type="bullet">
///   <item>Exporting large admin lists without buffering into memory</item>
///   <item>Real-time streaming to SSE (Server-Sent Events) endpoints</item>
///   <item>ETL pipelines / dashboard feeds that process admins as they arrive</item>
/// </list>
/// </para>
/// </summary>
public sealed record StreamAdminsQuery(
    Guid? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    bool? IsSuperAdmin = null
) : IStreamQuery<AdminListResponse>; // Complies with BE-005: IQuery
