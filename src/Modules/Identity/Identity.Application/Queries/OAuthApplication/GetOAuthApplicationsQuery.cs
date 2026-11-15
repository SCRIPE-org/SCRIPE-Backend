using Core.Application.Common;
using Identity.Application.DTOs.OAuthApplication;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Get paginated list of OAuth applications for the current user's tenant scope.
/// </summary>
public sealed record GetOAuthApplicationsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<OAuthApplicationListResponse>>>;
