using AstraFlow.Mediator;
using Core.Application.Common;
using Entitlements.Application.Queries.Commissions.GetCurrentTenantTransactions;
using Entitlements.Application.Queries.Connect;

namespace Entitlements.Application.Queries.Commissions.GetCurrentTenantTransactions;

/// <summary>
/// Get the current tenant's own transactions (JWT-scoped, no admin required).
/// Includes payments received, refunds, and financial summary.
/// Industry-standard merchant dashboard data.
/// </summary>
public sealed record GetCurrentTenantTransactionsQuery(
    string TenantId,
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    string? Type = null,
    DateTime? FromDate = null,
    DateTime? ToDate = null
) : IQuery<Result<TenantTransactionsResponse>>;
