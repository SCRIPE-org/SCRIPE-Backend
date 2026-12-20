using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Features.GetTenantEffectiveFeatures;

namespace Entitlements.Application.Queries.Features.GetTenantEffectiveFeatures;

/// <summary>
/// Get effective features for a specific tenant.
/// Resolves: Feature catalog → EditionFeature values → TenantFeatureOverride layering.
/// </summary>
public sealed record GetTenantEffectiveFeaturesQuery(string? TenantId = null)
    : IQuery<Result<List<TenantEffectiveFeatureResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "features.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
