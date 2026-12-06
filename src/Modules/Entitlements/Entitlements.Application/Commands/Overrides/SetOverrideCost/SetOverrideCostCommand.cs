using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Overrides.SetOverrideCost;
using Entitlements.Domain.Entities;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Overrides.SetOverrideCost;

/// <summary>Set or update the cost adjustment for a tenant feature override.</summary>
/// <remarks>
/// <c>AmountUsd</c> is a decimal financial figure where <c>0m</c> (its CLR default) is also a
/// real, deliberately-sendable business value -- a caller may legitimately want a free (zero-cost)
/// override. That default-value collision means the precise per-property
/// <see cref="IHasRestrictableFields"/> check ("non-default = sent") cannot distinguish "caller
/// means $0" from "caller didn't send AmountUsd at all", so this command implements
/// <see cref="IBlanketRestrictedWrite"/> instead: any restriction configured on "tenantfeatures"
/// refuses the entire write. See
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 2, handler 4.
/// </remarks>
/// <summary>
/// Represents the SetOverrideCostCommand type.
/// </summary>
public sealed record SetOverrideCostCommand(string OverrideId, decimal AmountUsd, string? Reason)
    : ICommand,
        IInvalidatesCache,
        IBlanketRestrictedWrite,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Pricing:"];

    /// <summary>
    /// FLS write-path enforcement resource key -- "tenantfeatures" (shared with
    /// <c>SetFeatureOverrideCommand</c>), per the Wave 2 rollout plan for this handler.
    /// </summary>
    public string RestrictableResource => "tenantfeatures";
}
