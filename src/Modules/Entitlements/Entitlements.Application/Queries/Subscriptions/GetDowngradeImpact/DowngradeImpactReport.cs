using Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;
using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.GetDowngradeImpact;

/// <summary>
/// Impact report showing which resources would overflow if the tenant
/// downgrades to the target edition.
/// </summary>
public sealed record DowngradeImpactReport(bool HasOverflow, List<ResourceOverflow> Overflows);
