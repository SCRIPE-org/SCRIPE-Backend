using Entitlements.Application.Queries.Billing.GetPlatformStripeDashboard;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Entitlements.Application.Queries.Billing.GetPlatformStripeDashboard;

/// <summary>
/// Query to retrieve the platform Stripe dashboard data.
/// Returns account info, balance, recent transactions, payouts, Connect summary, and quick links.
/// </summary>
public sealed record GetPlatformStripeDashboardQuery : IQuery<Result<PlatformStripeDashboardResponse>>;
