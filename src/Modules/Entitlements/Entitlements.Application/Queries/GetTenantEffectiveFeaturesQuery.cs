using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>
/// Get effective features for a specific tenant.
/// Resolves: Feature catalog → EditionFeature values → TenantFeatureOverride layering.
/// </summary>
public sealed record GetTenantEffectiveFeaturesQuery(string? TenantId = null)
    : IQuery<List<TenantEffectiveFeatureResponse>>;
