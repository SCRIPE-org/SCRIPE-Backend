using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Update an existing identity provider (partial update).
/// </summary>
public sealed record UpdateIdentityProviderCommand(
    string Id,
    string? Name,
    string? Slug,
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
    bool? EnabledForOperationalUsers,
    bool? EnabledForCustomerAccounts,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int? DisplayOrder,
    bool? IsActive = null,
    bool? TrustIdpMfa = null
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand, ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Explicit tenant scope (platform user tenant-scoped endpoints only); null = caller's own scope.</summary>
    public Guid? TargetTenantId { get; init; }

    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the identity provider record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when an identity provider is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["IdentityProvider:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "identity_provider.updated";
}
