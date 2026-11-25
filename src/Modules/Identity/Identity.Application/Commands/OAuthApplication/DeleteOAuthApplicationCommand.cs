using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Delete an OAuth application.
/// </summary>
public sealed record DeleteOAuthApplicationCommand(string Id)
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

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an OAuth application is deleted.</summary>
    public string[] CachePrefixesToInvalidate => ["OAuthApplication:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "oauth_app.deleted";
}
