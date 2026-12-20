using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Commissions.GetTransactionsByTenant;

namespace Entitlements.Application.Queries.Commissions.GetTransactionsByTenant;

/// <summary>
/// Get paginated payment transactions for a tenant.
/// TenantId = null means "all tenants" (super-admin only).
/// </summary>
public sealed record GetTransactionsByTenantQuery(string? TenantId, int Page, int PageSize)
    : IQuery<Result<PagedResult<PaymentTransactionResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "transactions.view";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;
}
