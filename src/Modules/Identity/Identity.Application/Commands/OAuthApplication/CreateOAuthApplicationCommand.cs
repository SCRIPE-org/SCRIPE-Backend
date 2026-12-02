using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.OAuthApplication;

/// <summary>
/// Create a new OAuth application. Returns encrypted ID + client credentials.
/// </summary>
public sealed record CreateOAuthApplicationCommand(
    string DisplayName,
    string? Protocol,
    string? SamlSpEntityId,
    string? SamlAcsUrl,
    string? SamlSpCertificate,
    string? ClientType,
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
)
    : ICommand<CreateOAuthApplicationResult>,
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

    /// <summary>Gets the cache key prefixes invalidated when an OAuth application is created.</summary>
    public string[] CachePrefixesToInvalidate => ["OAuthApplication:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "oauth_app.created";
}
