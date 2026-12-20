using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Analytics.GetMrrMovement;

namespace Entitlements.Application.Queries.Analytics.GetMrrMovement;

/// <summary>
/// Get MRR movement waterfall by month.
/// </summary>
public sealed record GetMrrMovementQuery(DateTime? From, DateTime? To, Guid? TenantId)
    : IQuery<Result<MrrMovementResponse>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "revenue_analytics.view";
}
