using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

/// <summary>
/// Get employmentRecords with pagination
/// </summary>
public sealed record GetEmploymentRecordsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<EmploymentRecordListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

/// <summary>
/// Get employmentRecord by ID — cached for 10 minutes
/// </summary>
public sealed record GetEmploymentRecordByIdQuery(string Id)
    : IQuery<Result<EmploymentRecordResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string CacheKey => $"EmploymentRecords:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
