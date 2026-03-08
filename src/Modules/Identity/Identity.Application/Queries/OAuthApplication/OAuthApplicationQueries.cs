using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Application.DTOs.OAuthApplication;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Get paginated list of OAuth applications for the current user's tenant scope.
/// </summary>
public sealed record GetOAuthApplicationsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<OAuthApplicationListResponse>>;

/// <summary>
/// Get OAuth application by encrypted ID.
/// </summary>
public sealed record GetOAuthApplicationByIdQuery(string Id) : IQuery<OAuthApplicationResponse>;
