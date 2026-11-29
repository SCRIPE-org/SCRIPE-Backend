using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetFeatures;

namespace Entitlements.Application.Queries.Features.GetFeatures;

/// <summary>
/// Get features with pagination
/// </summary>
public sealed record GetFeaturesQuery(int Page = 1, int PageSize = 20, string? Search = null)
    : IQuery<Result<PagedResult<FeatureListResponse>>>;
