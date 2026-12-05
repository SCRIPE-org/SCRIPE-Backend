using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public sealed record GetWorkSchedulesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<WorkScheduleListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed record GetWorkScheduleByIdQuery(string Id)
    : IQuery<Result<WorkScheduleResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string CacheKey => $"WorkSchedules:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
