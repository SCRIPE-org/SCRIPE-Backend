using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

/// <summary>
/// Get staffAvailabilities with pagination
/// </summary>
public sealed record GetStaffAvailabilitiesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<StaffAvailabilityListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

/// <summary>
/// Get staffAvailability by ID — cached for 10 minutes
/// </summary>
public sealed record GetStaffAvailabilityByIdQuery(string Id)
    : IQuery<Result<StaffAvailabilityResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string CacheKey => $"StaffAvailabilities:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
