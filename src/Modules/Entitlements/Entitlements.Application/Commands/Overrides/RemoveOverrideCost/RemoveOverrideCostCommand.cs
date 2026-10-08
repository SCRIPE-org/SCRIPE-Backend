using Entitlements.Application.Commands.Overrides.RemoveOverrideCost;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Overrides.RemoveOverrideCost;

/// <summary>Remove the cost adjustment for a tenant feature override.</summary>
/// <summary>
/// Represents the RemoveOverrideCostCommand type.
/// </summary>
public sealed record RemoveOverrideCostCommand(string OverrideId) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Pricing:"];
}
