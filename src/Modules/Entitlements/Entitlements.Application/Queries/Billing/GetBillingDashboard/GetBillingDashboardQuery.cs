using Entitlements.Application.Queries.Billing.GetBillingDashboard;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Billing.GetBillingDashboard;

/// <summary>
/// Get billing dashboard KPIs — all computation is done server-side.
/// Optional currency filter to view dashboard in a specific currency.
/// </summary>
public sealed record GetBillingDashboardQuery(
    string? Currency
) : IQuery<Result<BillingDashboardResponse>>;
