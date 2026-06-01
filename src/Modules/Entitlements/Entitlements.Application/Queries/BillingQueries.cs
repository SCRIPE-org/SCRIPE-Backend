using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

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

/// <summary>
/// Get a single invoice with all line items and payment transactions.
/// </summary>
public sealed record GetInvoiceByIdQuery(string Id)
    : IQuery<Result<InvoiceResponse>>;

/// <summary>
/// Get paginated payment transactions for a tenant.
/// TenantId = null means "all tenants" (super-admin only).
/// </summary>
public sealed record GetTransactionsByTenantQuery(
    string? TenantId,
    int Page,
    int PageSize
) : IQuery<Result<PagedResult<PaymentTransactionResponse>>>;

/// <summary>
/// Get billing dashboard KPIs — all computation is done server-side.
/// Optional currency filter to view dashboard in a specific currency.
/// </summary>
public sealed record GetBillingDashboardQuery(
    string? Currency
) : IQuery<Result<BillingDashboardResponse>>;

/// <summary>
/// Generate a PDF for a specific invoice — server-side rendering.
/// Returns raw PDF bytes for download.
/// </summary>
public sealed record GetInvoicePdfQuery(string InvoiceId) : IQuery<Result<byte[]>>;
