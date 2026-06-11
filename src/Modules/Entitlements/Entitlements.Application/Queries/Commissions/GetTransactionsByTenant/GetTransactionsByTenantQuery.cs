using Entitlements.Application.Queries.Commissions.GetTransactionsByTenant;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Commissions.GetTransactionsByTenant;

/// <summary>
/// Get paginated payment transactions for a tenant.
/// TenantId = null means "all tenants" (super-admin only).
/// </summary>
public sealed record GetTransactionsByTenantQuery(
    string? TenantId,
    int Page,
    int PageSize
) : IQuery<Result<PagedResult<PaymentTransactionResponse>>>;
