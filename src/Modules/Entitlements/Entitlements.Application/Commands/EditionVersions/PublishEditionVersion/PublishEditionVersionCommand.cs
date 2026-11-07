using Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;

/// <summary>Publish an edition version with a rollout strategy.</summary>
/// <summary>
/// Represents the PublishEditionVersionCommand type.
/// </summary>
public sealed record PublishEditionVersionCommand(
    string EditionId,
    string VersionId,
    string RolloutStrategy,
    DateTime? ScheduledAt,
    int? CanaryPercentage
) : ICommand, IInvalidatesCache, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:", "EditionVersions:"];
    public string WebhookEventType => "edition_version.published";
}
