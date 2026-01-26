using Core.Application.Common;
using Core.Application.Messaging;

namespace Identity.Application.Queries.Site;

/// <summary>
/// Get sites query with pagination
/// </summary>
public sealed record GetSitesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? ParentSiteId = null
) : IQuery<PagedResult<DTOs.Site.SiteListResponse>>;
