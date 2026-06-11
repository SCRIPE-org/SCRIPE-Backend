using Entitlements.Application.Queries.Billing.GetInvoices;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Billing.GetInvoices;

/// <summary>
/// Get paginated list of invoices.
/// TenantId = null means "all tenants" (super-admin only — enforced by controller permission).
/// </summary>
public sealed record GetInvoicesQuery(
    string? TenantId,
    int Page,
    int PageSize,
    string? Status
) : IQuery<Result<PagedResult<InvoiceListResponse>>>;
