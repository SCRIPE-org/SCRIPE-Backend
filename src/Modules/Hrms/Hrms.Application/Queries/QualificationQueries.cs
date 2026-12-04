using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

/// <summary>
/// Get qualifications with pagination
/// </summary>
public sealed record GetQualificationsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<QualificationListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

/// <summary>
/// Get qualification by ID — cached for 10 minutes
/// </summary>
public sealed record GetQualificationByIdQuery(string Id)
    : IQuery<Result<QualificationResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string CacheKey => $"Qualifications:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
