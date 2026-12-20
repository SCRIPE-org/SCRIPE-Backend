using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Overrides.RemoveOverrideCost;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Overrides.RemoveOverrideCost;

/// <summary>Remove the cost adjustment for a tenant feature override.</summary>
/// <summary>
/// Represents the RemoveOverrideCostCommand type.
/// </summary>
public sealed record RemoveOverrideCostCommand(string OverrideId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Pricing:"];
}
