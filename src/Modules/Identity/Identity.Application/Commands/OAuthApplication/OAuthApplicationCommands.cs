using Core.Application.Caching;
using Core.Application.Abstractions;
using AstraFlow.Mediator;

using Core.Application.Common;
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
) : ICommand<CreateOAuthApplicationResult>, IWebhookEmitter, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["OAuthApplication:"];

    public string WebhookEventType => "oauth_app.created";
}

/// <summary>
/// Result of CreateOAuthApplicationCommand — includes the generated client credentials.
/// </summary>
public sealed record CreateOAuthApplicationResult(
    string Id,
    string ClientId,
    string? ClientSecret // Shown only once on creation
);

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
) : ICommand, IWebhookEmitter
{
    public byte[]? RowVersion { get; set; }

    public string WebhookEventType => "oauth_app.updated";
}

/// <summary>
/// Delete an OAuth application.
/// </summary>
public sealed record DeleteOAuthApplicationCommand(string Id) : ICommand, IWebhookEmitter
{
    public string WebhookEventType => "oauth_app.deleted";
}

/// <summary>
/// Regenerate the client secret for a confidential OAuth application.
/// Returns the client ID and new plain secret (shown once).
/// </summary>
public sealed record RegenerateOAuthSecretCommand(string Id)
    : ICommand<RegenerateOAuthSecretResult>, IWebhookEmitter
{
    public string WebhookEventType => "oauth_app.secret_regenerated";
}

/// <summary>
/// Result of secret regeneration — matches frontend RegenerateSecretResultJson.
/// </summary>
public sealed record RegenerateOAuthSecretResult(string ClientId, string NewClientSecret);
