using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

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
    bool? EnabledForAdmins,
    bool? EnabledForUsers,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int? DisplayOrder
) : ICommand, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets or sets the optimistic concurrency token for the identity provider record.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets the cache key prefixes invalidated when an identity provider is updated.</summary>
    public string[] CachePrefixesToInvalidate => ["IdentityProvider:"];

    /// <summary>Gets the webhook event type emitted by this command.</summary>
    public string WebhookEventType => "identity_provider.updated";
}
