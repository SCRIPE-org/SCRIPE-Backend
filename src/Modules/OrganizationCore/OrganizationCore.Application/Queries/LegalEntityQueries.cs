using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Get legalEntities with pagination
/// </summary>
public sealed record GetLegalEntitiesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<LegalEntityListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
}

/// <summary>
/// Get legalEntity by ID — cached for 10 minutes
/// </summary>
public sealed record GetLegalEntityByIdQuery(string Id)
    : IQuery<Result<LegalEntityResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "OrganizationCore.Enabled";
    public string CacheKey => $"LegalEntities:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
