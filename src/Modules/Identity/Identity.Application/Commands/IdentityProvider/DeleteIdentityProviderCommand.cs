using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Delete an identity provider.
/// </summary>
public sealed record DeleteIdentityProviderCommand(string Id)
    : ICommand,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Explicit tenant scope (platform admin tenant-scoped endpoints only); null = caller's own scope.</summary>
    public Guid? TargetTenantId { get; init; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an identity provider is deleted.</summary>
    public string[] CachePrefixesToInvalidate => ["IdentityProvider:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "identity_provider.deleted";
}
