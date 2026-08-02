using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using CustomFields.Application.DTOs;

namespace CustomFields.Application.Queries;

/// <summary>
/// Get customFields with pagination
/// </summary>
public sealed record GetCustomFieldsQuery(
int Page = 1,
int PageSize = 20,
string? Search = null,
string? EntityTypeKey = null
) : IQuery<Result<PagedResult<CustomFieldListResponse>>>;

/// <summary>
/// Get customField by ID — cached for 10 minutes
/// </summary>
public sealed record GetCustomFieldByIdQuery(string Id) : IQuery<Result<CustomFieldResponse>>, ICacheable
{
    public string CacheKey => $"CustomFields:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
