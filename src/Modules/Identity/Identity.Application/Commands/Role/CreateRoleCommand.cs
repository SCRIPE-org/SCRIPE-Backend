using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Create role command — invalidates role cache
/// </summary>
public sealed record CreateRoleCommand(
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    string? TenantId,
    int Priority = 0,
    string? DefaultLandingTarget = null,
    bool IsLandingEnforced = false
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IWebhookEmitter, IIdempotentCommand
{
    /// <summary>
    /// Gets or sets the idempotency key for deduplicating retried requests.
    /// </summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>
    /// Gets the cache key prefixes invalidated when this command completes.
    /// </summary>
    public string[] CachePrefixesToInvalidate => ["Roles:"];

    /// <summary>
    /// Gets the feature flag required to execute this command.
    /// </summary>
    public string RequiredFeatureName => "Identity.Roles.Enabled";

    /// <summary>
    /// Gets the webhook event type emitted after this command succeeds.
    /// </summary>
    public string WebhookEventType => "role.created";
}
