using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;

/// <summary>
/// Direct-apply feature changes to an edition WITHOUT creating a version.
/// Immediately updates edition features and syncs all affected tenants.
/// </summary>
/// <remarks>
/// FLS write-path Tier 2: implements <see cref="IBlanketRestrictedWrite"/> for the shared
/// "editions" resource (same key as <c>UpdateEditionCommand</c> and the already-shipped
/// <c>SetEditionPricesCommand</c>) -- structurally forced, not a judgment call. This command
/// carries <c>FeatureValues</c> as a <c>Dictionary&lt;string,string&gt;</c> plus an optional
/// <c>DisplayLabelOverrides</c> dictionary; no named property maps to an individual feature or
/// label, so the precise per-property <see cref="IHasRestrictableFields"/> check cannot see
/// what is actually being written at all. No restrictable-field candidates were identified on
/// this particular write surface (feature/plan-config values, not PII or financial data), but the
/// marker is wired anyway for consistency with the shared "editions" resource.
/// </remarks>
/// <summary>
/// Represents the DirectApplyEditionFeaturesCommand type.
/// </summary>
public sealed record DirectApplyEditionFeaturesCommand(
    string EditionId,
    Dictionary<string, string> FeatureValues,
    /// <summary>Optional marketing display label overrides per feature name: featureName â†’ (en, ar).</summary>
    Dictionary<string, (string? En, string? Ar)>? DisplayLabelOverrides = null,
    /// <summary>Optional highlight overrides per feature name: featureName â†’ (isHighlight, highlightOrder).</summary>
    Dictionary<string, (bool IsHighlight, int HighlightOrder)>? HighlightOverrides = null
)
    : ICommand,
        IInvalidatesCache,
        IBlanketRestrictedWrite,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "editions.update";

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate =>
        ["Editions:", "EditionVersions:", "Features:", "AuthorizedNavigation:"];
    public string RestrictableResource => "editions";
}
