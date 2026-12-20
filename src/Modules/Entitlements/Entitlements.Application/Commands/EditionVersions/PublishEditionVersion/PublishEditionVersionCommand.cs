using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.EditionVersions.PublishEditionVersion;
using Entitlements.Application.DTOs;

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
)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "editions.update";

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate =>
        ["Editions:", "EditionVersions:", "Features:", "AuthorizedNavigation:"];
    public string WebhookEventType => "edition_version.published";
}
