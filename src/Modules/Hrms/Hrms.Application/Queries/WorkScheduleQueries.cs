using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public sealed record GetWorkSchedulesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<WorkScheduleListResponse>>>;

public sealed record GetWorkScheduleByIdQuery(string Id) : IQuery<Result<WorkScheduleResponse>>, ICacheable
{
    public string CacheKey => $"WorkSchedules:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
