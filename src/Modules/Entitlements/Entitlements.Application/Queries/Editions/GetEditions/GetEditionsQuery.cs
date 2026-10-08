using Entitlements.Application.Queries.Editions.GetEditions;
using Core.Application.Caching;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Editions.GetEditions;

/// <summary>Get paginated list of editions.</summary>
/// <summary>
/// Represents the GetEditionsQuery type.
/// </summary>
public sealed record GetEditionsQuery(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    bool IncludeRetired = false,
    Guid? VisibleToTenantId = null
) : IQuery<Result<PagedResult<EditionListResponse>>>;
