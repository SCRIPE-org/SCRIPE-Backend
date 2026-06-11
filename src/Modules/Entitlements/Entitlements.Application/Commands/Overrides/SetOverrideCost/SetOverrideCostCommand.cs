using Entitlements.Application.Commands.Overrides.SetOverrideCost;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Overrides.SetOverrideCost;

/// <summary>Set or update the cost adjustment for a tenant feature override.</summary>
public sealed record SetOverrideCostCommand(string OverrideId, decimal AmountUsd, string? Reason)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Pricing:"];
}
