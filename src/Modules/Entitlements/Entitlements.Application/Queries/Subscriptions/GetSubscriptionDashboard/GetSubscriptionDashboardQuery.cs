using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;

/// <summary>Get full subscription analytics dashboard.</summary>
/// <summary>
/// Represents the GetSubscriptionDashboardQuery type.
/// </summary>
public sealed record GetSubscriptionDashboardQuery()
    : IQuery<Result<SubscriptionDashboardResponse>>,
        IRequireFeature,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "dashboard.view_system";

    /// <inheritdoc />
    public string RequiredFeatureName => "Identity.Dashboard.Enabled";
}
