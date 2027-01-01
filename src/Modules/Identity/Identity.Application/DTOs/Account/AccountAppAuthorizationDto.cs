namespace Identity.Application.DTOs.Account;

/// <summary>
/// Read-only summary of a permanent OAuth/OIDC application authorization granted by the signed-in principal.
/// Contains metadata only — never access tokens, refresh tokens, or client secrets.
/// </summary>
/// <param name="AuthorizationId">Opaque OpenIddict authorization identifier.</param>
/// <param name="ClientId">OAuth client identifier.</param>
/// <param name="DisplayName">Human-readable application display name, when available.</param>
/// <param name="Scopes">Scopes granted under this permanent authorization.</param>
/// <param name="CreatedAtUtc">UTC timestamp when the authorization was created.</param>
/// <param name="TenantId">Bound tenant identifier (<c>"D"</c> format), or null for tenantless platform users.</param>
public sealed record AccountAppAuthorizationDto(
    string AuthorizationId,
    string ClientId,
    string? DisplayName,
    IReadOnlyList<string> Scopes,
    DateTime? CreatedAtUtc,
    string? TenantId
);
