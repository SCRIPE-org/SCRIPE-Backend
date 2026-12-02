namespace Identity.Application.Queries.ValidateOidcClientCredentials;

/// <summary>
/// Active OAuth application metadata returned after validating a <c>client_credentials</c> client.
/// </summary>
/// <param name="ClientId">The verified OAuth client identifier.</param>
/// <param name="DisplayName">Human-readable application display name.</param>
/// <param name="AccessTokenLifetimeMinutes">Configured access token lifetime in minutes.</param>
/// <param name="TenantId">Optional owning tenant identifier for tenant-scoped clients.</param>
public sealed record OidcClientCredentialsValidationDto(
    string ClientId,
    string DisplayName,
    int AccessTokenLifetimeMinutes,
    Guid? TenantId = null
);
