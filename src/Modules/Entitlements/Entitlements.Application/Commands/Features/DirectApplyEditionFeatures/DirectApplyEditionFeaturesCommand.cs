using Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Features.DirectApplyEditionFeatures;

/// <summary>
/// Direct-apply feature changes to an edition WITHOUT creating a version.
/// Immediately updates edition features and syncs all affected tenants.
/// </summary>
public sealed record DirectApplyEditionFeaturesCommand(
    string EditionId,
    Dictionary<string, string> FeatureValues,
    /// <summary>Optional marketing display label overrides per feature name: featureName → (en, ar).</summary>
    Dictionary<string, (string? En, string? Ar)>? DisplayLabelOverrides = null
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}
