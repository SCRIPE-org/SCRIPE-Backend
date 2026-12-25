using Core.Application.Abstractions;
using Identity.Application.DTOs.User;

namespace Identity.Application.Queries.User;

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
public sealed record StreamUsersQuery(
    Guid? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    bool? IsSuperAdmin = null
) : IStreamQuery<UserListResponse>; // Complies with BE-005: IQuery
