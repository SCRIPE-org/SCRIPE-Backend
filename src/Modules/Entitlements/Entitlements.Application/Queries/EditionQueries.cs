using Core.Application.Caching;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>Get paginated list of editions.</summary>
public sealed record GetEditionsQuery(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    bool IncludeRetired = false,
    Guid? VisibleToTenantId = null
) : IQuery<PagedResult<EditionListResponse>>;

/// <summary>Get edition details with feature values.</summary>
public sealed record GetEditionByIdQuery(string Id) : IQuery<EditionResponse>, ICacheable
{
    public string CacheKey => $"Editions:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
