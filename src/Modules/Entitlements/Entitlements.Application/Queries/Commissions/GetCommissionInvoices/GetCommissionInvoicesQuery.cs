using Entitlements.Application.Queries.Commissions.GetCommissionInvoices;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Commissions.GetCommissionInvoices;

/// <summary>
/// Query to fetch get commission invoices information.
/// </summary>
public sealed record GetCommissionInvoicesQuery(
    string? TenantId,
    int Page,
    int PageSize,
    string? Status,
    DateTime? FromDate,
    DateTime? ToDate) : IQuery<Result<PagedResult<CommissionInvoiceResponse>>>;
