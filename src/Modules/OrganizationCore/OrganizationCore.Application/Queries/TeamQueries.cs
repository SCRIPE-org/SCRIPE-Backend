using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Get teams with pagination
/// </summary>
public sealed record GetTeamsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<TeamListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
}

/// <summary>
/// Get team by ID — cached for 10 minutes
/// </summary>
public sealed record GetTeamByIdQuery(string Id)
    : IQuery<Result<TeamResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string CacheKey => $"Teams:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
