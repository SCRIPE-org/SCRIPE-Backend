using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public sealed record GetJobGradesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<JobGradeListResponse>>>;

public sealed record GetJobGradeByIdQuery(string Id) : IQuery<Result<JobGradeResponse>>, ICacheable
{
    public string CacheKey => $"JobGrades:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
