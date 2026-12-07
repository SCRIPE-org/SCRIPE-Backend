using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Queries.Connect;
using Entitlements.Application.Queries.Connect.GetConnectAccounts;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Connect.GetConnectAccounts;

/// <summary>Get paginated list of all Connect accounts (platform admin).</summary>
/// <summary>
/// Represents the GetConnectAccountsQuery type.
/// </summary>
public sealed record GetConnectAccountsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null
) : IQuery<Result<PagedResult<ConnectAccountListResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "stripe_connect.view";
}
