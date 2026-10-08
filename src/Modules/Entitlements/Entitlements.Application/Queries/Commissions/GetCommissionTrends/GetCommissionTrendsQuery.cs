using Entitlements.Application.Queries.Commissions.GetCommissionTrends;
using Entitlements.Application.Queries.Connect;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Entitlements.Application.Queries.Commissions.GetCommissionTrends;

/// <summary>Get commission trends for charting (daily aggregates).</summary>
/// <summary>
/// Represents the GetCommissionTrendsQuery type.
/// </summary>
public sealed record GetCommissionTrendsQuery(
    int Days = 30,
    string? TenantId = null
) : IQuery<Result<IReadOnlyList<CommissionTrendPoint>>>;
