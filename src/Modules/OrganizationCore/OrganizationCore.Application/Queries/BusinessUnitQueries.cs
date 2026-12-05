using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Get businessUnits with pagination
/// </summary>
public sealed record GetBusinessUnitsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<BusinessUnitListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
}

/// <summary>
/// Get businessUnit by ID — cached for 10 minutes
/// </summary>
public sealed record GetBusinessUnitByIdQuery(string Id)
    : IQuery<Result<BusinessUnitResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string CacheKey => $"BusinessUnits:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
