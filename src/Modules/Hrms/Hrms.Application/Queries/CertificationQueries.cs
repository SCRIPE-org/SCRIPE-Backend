using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

/// <summary>
/// Get certifications with pagination
/// </summary>
public sealed record GetCertificationsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<CertificationListResponse>>>;

/// <summary>
/// Get certification by ID — cached for 10 minutes
/// </summary>
public sealed record GetCertificationByIdQuery(string Id)
    : IQuery<Result<CertificationResponse>>,
        ICacheable
{
    public string CacheKey => $"Certifications:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
