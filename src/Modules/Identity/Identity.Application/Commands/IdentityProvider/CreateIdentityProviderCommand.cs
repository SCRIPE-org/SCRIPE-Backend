using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Create a new identity provider. Returns encrypted ID.
/// Gated by Identity.IdentityProviders.Enabled — without this, a tenant could register
/// SSO regardless of edition entitlement (widens the SF-1 SSO auto-link blast radius).
/// </summary>
public sealed record CreateIdentityProviderCommand(
    string Name,
    string Slug,
    string? Protocol,
    string? Authority,
    string? AuthorizationEndpoint,
    string? TokenEndpoint,
    string? UserInformationEndpoint,
    string? ClientId,
    string? ClientSecret,
    string? Scopes,
    string? RedirectUri,
    string? SamlIdpEntityId,
    string? SamlSsoUrl,
    string? SamlCertificate,
    string? ClaimMappingJson,
    bool EnabledForOperationalUsers,
    bool EnabledForCustomerAccounts,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder,
    bool? IsActive = null,
    bool? TrustIdpMfa = null
)
    : ICommand<string>,
        IRequireFeature,
        IWebhookEmitter,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Explicit tenant scope (platform user tenant-scoped endpoints only); null = caller's own scope.</summary>
    public Guid? TargetTenantId { get; init; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an identity provider is created.</summary>
    public string[] CachePrefixesToInvalidate => ["IdentityProvider:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.IdentityProviders.Enabled";

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "identity_provider.created";
}
