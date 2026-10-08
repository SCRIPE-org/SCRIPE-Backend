using Entitlements.Application.Queries.Connect.GetConnectDashboardLink;
using Core.Application.Common;
using AstraFlow.Mediator;

namespace Entitlements.Application.Queries.Connect.GetConnectDashboardLink;

/// <summary>Get the Stripe Express dashboard URL for a tenant.</summary>
/// <summary>
/// Represents the GetConnectDashboardLinkQuery type.
/// </summary>
public sealed record GetConnectDashboardLinkQuery(string TenantId)
    : IQuery<Result<string>>;
