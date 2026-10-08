using Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Queries.Subscriptions.GetSubscriptionDashboard;

/// <summary>Get full subscription analytics dashboard.</summary>
/// <summary>
/// Represents the GetSubscriptionDashboardQuery type.
/// </summary>
public sealed record GetSubscriptionDashboardQuery() : IQuery<Result<SubscriptionDashboardResponse>>;
