using Entitlements.Application.Queries.Commissions.GetCommissionDashboard;
using Entitlements.Application.Queries.Connect;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Entitlements.Application.Queries.Commissions.GetCommissionDashboard;

/// <summary>Get platform-wide commission dashboard stats.</summary>
/// <summary>
/// Represents the GetCommissionDashboardQuery type.
/// </summary>
public sealed record GetCommissionDashboardQuery()
    : IQuery<Result<CommissionDashboardResponse>>;
