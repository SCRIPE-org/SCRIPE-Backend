using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

/// <summary>
/// Get staffCompetencies with pagination
/// </summary>
public sealed record GetStaffCompetenciesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<StaffCompetencyListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

/// <summary>
/// Get staffCompetency by ID — cached for 10 minutes
/// </summary>
public sealed record GetStaffCompetencyByIdQuery(string Id)
    : IQuery<Result<StaffCompetencyResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string CacheKey => $"StaffCompetencies:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
