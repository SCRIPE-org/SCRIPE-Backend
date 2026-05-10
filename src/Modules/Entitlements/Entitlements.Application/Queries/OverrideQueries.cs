using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>Get all feature overrides for a tenant.</summary>
public sealed record GetTenantOverridesQuery(string TenantId)
    : IQuery<List<FeatureOverrideResponse>>;

/// <summary>Get all resolved (effective) feature values for a tenant.</summary>
public sealed record GetResolvedFeaturesQuery(string TenantId) : IQuery<List<ResolvedFeatureDto>>;
