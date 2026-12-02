using Identity.Application.Commands.Auth;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Result of <see cref="InitiateAdminExternalLoginLinkCommand"/>.
/// </summary>
/// <param name="AuthorizationUrl">Absolute IdP URL the browser must be redirected to.</param>
/// <param name="Protocol">oidc | oauth2 | saml.</param>
/// <param name="State">Opaque server-side state handle (OIDC/OAuth2 only; null for SAML where it is the RelayState).</param>
public sealed record InitiateExternalLinkResultDto(
    string AuthorizationUrl,
    string Protocol,
    string? State = null
);
