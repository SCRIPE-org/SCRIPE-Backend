using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Overrides.GetTenantOverrides;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Overrides.GetTenantOverrides;

/// <summary>Get all feature overrides for a tenant.</summary>
/// <summary>
/// Represents the GetTenantOverridesQuery type.
/// </summary>
public sealed record GetTenantOverridesQuery(string TenantId)
    : IQuery<Result<List<FeatureOverrideResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "features.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
