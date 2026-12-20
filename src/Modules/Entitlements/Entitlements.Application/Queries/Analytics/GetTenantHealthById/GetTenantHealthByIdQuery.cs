using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetTenantHealthById;

namespace Entitlements.Application.Queries.Analytics.GetTenantHealthById;

/// <summary>
/// Get detailed health breakdown for a single tenant.
/// </summary>
public sealed record GetTenantHealthByIdQuery(Guid TenantId)
    : IQuery<Result<TenantHealthScoreResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission =>
        "revenue_analytics.view_health";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
