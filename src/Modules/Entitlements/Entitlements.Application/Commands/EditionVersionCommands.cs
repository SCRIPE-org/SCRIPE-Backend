using Core.Application.Caching;
using Core.Application.Messaging;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands;

/// <summary>Create a new draft version of an edition with feature values snapshot.</summary>
public sealed record CreateEditionVersionCommand(
    string EditionId,
    string? ChangeNotes,
    Dictionary<string, string>? FeatureValues = null,
    /// <summary>Optional pricing to attach to this version. Null = no pricing change.</summary>
    List<PricingSnapshotItem>? PricingSnapshot = null
) : ICommand<string>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}

/// <summary>Publish an edition version with a rollout strategy.</summary>
public sealed record PublishEditionVersionCommand(
    string EditionId,
    string VersionId,
    string RolloutStrategy,
    DateTime? ScheduledAt,
    int? CanaryPercentage
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}

/// <summary>Cancel a pending/rolling edition version.</summary>
public sealed record CancelEditionVersionCommand(string EditionId, string VersionId)
    : ICommand,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}

/// <summary>
/// Direct-apply feature changes to an edition WITHOUT creating a version.
/// Immediately updates edition features and syncs all affected tenants.
/// </summary>
public sealed record DirectApplyEditionFeaturesCommand(
    string EditionId,
    Dictionary<string, string> FeatureValues
) : ICommand, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
}

/// <summary>DTO for pricing snapshot items attached to a version.</summary>
public sealed record PricingSnapshotItem(string Currency, string BillingCycle, decimal Amount);
