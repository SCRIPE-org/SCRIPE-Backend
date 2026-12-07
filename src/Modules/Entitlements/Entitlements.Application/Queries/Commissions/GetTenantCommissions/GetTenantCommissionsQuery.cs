using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Queries.Commissions.GetTenantCommissions;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Commissions.GetTenantCommissions;

/// <summary>Get paginated commissions for a specific tenant.</summary>
/// <summary>
/// Represents the GetTenantCommissionsQuery type.
/// </summary>
public sealed record GetTenantCommissionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null
) : IQuery<Result<PagedResult<CommissionResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "commissions.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
