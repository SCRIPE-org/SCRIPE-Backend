using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Regenerate the client secret for a confidential OAuth application.
/// Returns the client ID and new plain secret (shown once).
/// </summary>
public sealed record RegenerateOAuthSecretCommand(string Id)
    : ICommand<RegenerateOAuthSecretResult>,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an OAuth client secret is regenerated.</summary>
    public string[] CachePrefixesToInvalidate => ["OAuthApplication:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "oauth_app.secret_regenerated";
}
