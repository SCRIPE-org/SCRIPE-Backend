using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Commissions.GetCommissionInvoices;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Queries.Commissions.GetCommissionInvoices;

/// <summary>
/// Query criteria record used to fetch records for get commission invoices query.
/// Contains fields such as TenantId, Page, PageSize, Status.
/// </summary>
public sealed record GetCommissionInvoicesQuery(
    string? TenantId,
    int Page,
    int PageSize,
    string? Status,
    DateTime? FromDate,
    DateTime? ToDate
) : IQuery<Result<PagedResult<CommissionInvoiceResponse>>>,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "commissions.view";
}
