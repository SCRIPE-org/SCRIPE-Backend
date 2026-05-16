using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Queries;

/// <summary>
/// Get effective features for a specific tenant.
/// Resolves: Feature catalog → EditionFeature values → TenantFeatureOverride layering.
/// </summary>
public sealed record GetTenantEffectiveFeaturesQuery(string? TenantId = null)
    : IRequest<Result<List<TenantEffectiveFeatureResponse>>>;
