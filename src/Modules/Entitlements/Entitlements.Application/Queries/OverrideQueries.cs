using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Queries;

/// <summary>Get all feature overrides for a tenant.</summary>
public sealed record GetTenantOverridesQuery(string TenantId)
    : IRequest<Result<List<FeatureOverrideResponse>>>;

/// <summary>Get all resolved (effective) feature values for a tenant.</summary>
public sealed record GetResolvedFeaturesQuery(string TenantId) : IRequest<Result<List<ResolvedFeatureDto>>>;
