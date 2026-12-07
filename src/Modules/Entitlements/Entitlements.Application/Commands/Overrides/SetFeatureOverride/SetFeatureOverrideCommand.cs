using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.Overrides.SetFeatureOverride;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Overrides.SetFeatureOverride;

/// <summary>Set (add or update) a feature override for a tenant.</summary>
/// <remarks>
/// <c>Value</c> is an opaque string wrapper (interpreted per the target feature's
/// <c>FeatureValueType</c> -- "true"/"false", an integer, or freeform text) whose CLR default is
/// <c>null</c>, not <c>""</c>; every real business value ("0", "false", "") is still non-default
/// and this is a "Set" write where a real Value is always required, so the precise per-property
/// <see cref="IHasRestrictableFields"/> check has no default-collision here and is used instead of
/// <see cref="IBlanketRestrictedWrite"/>. <c>Reason</c> is nullable and unconditionally assigned
/// by the handler on both the create and update paths (no <c>!= null</c> guard) -- omitting it
/// (sending <c>null</c>) passes the restriction check as "not sent" but still overwrites any
/// existing <c>Reason</c> with <c>null</c>, the same accepted trade-off already shipped on
/// <c>UpdateAdminCommandHandler</c> and Wave 1's PartyKernel/Hrms commands, not a bug to fix here.
/// See <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 2, handler 3.
/// </remarks>
/// <summary>
/// Represents the SetFeatureOverrideCommand type.
/// </summary>
public sealed record SetFeatureOverrideCommand(
    string TenantId,
    string FeatureId,
    string Value,
    string? Reason
)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IWebhookEmitter,
        IHasRestrictableFields,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "features.override";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Features:"];
    public string RequiredFeatureName => "Entitlements.TenantOverrides.Enabled";
    public string WebhookEventType => "tenant_feature.overridden";

    /// <summary>
    /// FLS write-path enforcement resource key -- "tenantfeatures" (shared with
    /// <c>SetOverrideCostCommand</c>), per the Wave 2 rollout plan for this handler.
    /// </summary>
    public string RestrictableResource => "tenantfeatures";
}
