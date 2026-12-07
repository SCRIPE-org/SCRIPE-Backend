using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Commissions.GetCommissionLedgers;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Commissions.GetCommissionLedgers;

/// <summary>
/// Query criteria record used to fetch records for get commission ledgers query.
/// Contains fields such as TenantId, Page, PageSize, Status.
/// </summary>
public sealed record GetCommissionLedgersQuery(
    string? TenantId,
    int Page,
    int PageSize,
    string? Status,
    PaymentGatewayType? Gateway,
    DateTime? FromDate,
    DateTime? ToDate
) : IQuery<Result<PagedResult<CommissionLedgerResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "commissions.view";
}
