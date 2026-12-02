using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Update an OAuth application (partial update).
/// </summary>
public sealed record UpdateOAuthApplicationCommand(
    string Id,
    string? DisplayName,
    string? Protocol,
    string? SamlSpEntityId,
    string? SamlAcsUrl,
    string? SamlSpCertificate,
    string? RedirectUrisJson,
    string? PostLogoutRedirectUrisJson,
    string? AllowedScopes,
    string? AllowedGrantTypes,
    bool? RequireConsent,
    bool? RequirePkce,
    string? LogoUri,
    string? Description,
    int? AccessTokenLifetimeMinutes,
    int? RefreshTokenLifetimeDays
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand, ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the OAuth application record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when an OAuth application is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["OAuthApplication:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "oauth_app.updated";
}
