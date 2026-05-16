using Core.Application.Abstractions;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Create a new identity provider. Returns encrypted ID.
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
) : IRequest<Result<string>>, IWebhookEmitter
{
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
) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "identity_provider.updated";
}

/// <summary>
/// Delete an identity provider.
/// </summary>
public sealed record DeleteIdentityProviderCommand(string Id) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "identity_provider.deleted";
}

/// <summary>
/// Test the connection to an identity provider's authority.
/// </summary>
public sealed record TestIdentityProviderConnectionCommand(string Id)
    : IRequest<Result<Identity.Application.DTOs.IdentityProvider.TestConnectionResult>>;
