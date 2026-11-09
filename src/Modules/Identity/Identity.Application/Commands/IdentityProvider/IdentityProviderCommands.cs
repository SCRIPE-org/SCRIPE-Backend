using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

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
    bool EnabledForAdmins,
    bool EnabledForUsers,
    string? IconUrl,
    string? ButtonColor,
    string? ButtonLabel,
    int DisplayOrder
) : ICommand<string>, IRequireFeature, IWebhookEmitter, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["IdentityProvider:"];

    public string RequiredFeatureName => "Identity.IdentityProviders.Enabled";

    public string WebhookEventType => "identity_provider.created";
}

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
) : ICommand, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string WebhookEventType => "identity_provider.updated";
}

/// <summary>
/// Delete an identity provider.
/// </summary>
public sealed record DeleteIdentityProviderCommand(string Id)
    : ICommand,
        IWebhookEmitter,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string WebhookEventType => "identity_provider.deleted";
}

/// <summary>
/// Test the connection to an identity provider's authority.
/// </summary>
public sealed record TestIdentityProviderConnectionCommand(string Id)
    : ICommand<Identity.Application.DTOs.IdentityProvider.TestConnectionResult>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}
