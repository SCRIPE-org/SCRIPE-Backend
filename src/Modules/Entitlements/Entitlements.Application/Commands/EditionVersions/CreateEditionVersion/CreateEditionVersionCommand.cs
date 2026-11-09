using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Commands.EditionVersions.CreateEditionVersion;

/// <summary>Create a new draft version of an edition with feature values snapshot.</summary>
/// <summary>
/// Represents the CreateEditionVersionCommand type.
/// </summary>
public sealed record CreateEditionVersionCommand(
    string EditionId,
    string? ChangeNotes,
    Dictionary<string, string>? FeatureValues = null,
    /// <summary>Optional pricing to attach to this version. Null = no pricing change.</summary>
    List<PricingSnapshotItem>? PricingSnapshot = null
) : ICommand<string>, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
    public string WebhookEventType => "edition_version.created";
}
