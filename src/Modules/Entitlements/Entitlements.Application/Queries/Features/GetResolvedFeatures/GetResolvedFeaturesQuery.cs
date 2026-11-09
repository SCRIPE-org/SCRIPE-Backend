using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetResolvedFeatures;

namespace Entitlements.Application.Queries.Features.GetResolvedFeatures;

/// <summary>Get all resolved (effective) feature values for a tenant.</summary>
/// <summary>
/// Represents the GetResolvedFeaturesQuery type.
/// </summary>
public sealed record GetResolvedFeaturesQuery(string TenantId)
    : IQuery<Result<List<ResolvedFeatureDto>>>;
