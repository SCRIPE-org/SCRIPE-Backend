using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Queries.Commissions.GetAllCommissions;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Commissions.GetAllCommissions;

/// <summary>Get paginated commissions across all tenants (platform dashboard).</summary>
/// <summary>
/// Represents the GetAllCommissionsQuery type.
/// </summary>
public sealed record GetAllCommissionsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null
) : IQuery<Result<PagedResult<CommissionResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "commissions.view";
}
