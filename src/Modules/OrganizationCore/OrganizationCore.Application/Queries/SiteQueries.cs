using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Get sites with pagination
/// </summary>
public sealed record GetSitesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<SiteListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
}

/// <summary>
/// Get site by ID — cached for 10 minutes
/// </summary>
public sealed record GetSiteByIdQuery(string Id)
    : IQuery<Result<SiteResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string CacheKey => $"Sites:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
