using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Queries.Commissions.GetTopTenants;
using Entitlements.Application.Queries.Connect;

namespace Entitlements.Application.Queries.Commissions.GetTopTenants;

/// <summary>Get top revenue-generating tenants.</summary>
/// <summary>
/// Represents the GetTopTenantsQuery type.
/// </summary>
public sealed record GetTopTenantsQuery(int Top = 10, DateTime? FromDate = null)
    : IQuery<Result<IReadOnlyList<TopTenantResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "commissions.view";
}
