namespace Identity.Application.Abstractions;

/// <summary>
/// Initiation context captured when starting an OIDC/OAuth2/SAML login or linking flow.
/// </summary>
public sealed record ExternalLoginInitiationContext(
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    string? TargetTenantId = null,
    string? TargetTenantCode = null,
    bool StaySignedIn = false,
    string? ExpectedPrincipalType = null,
    string? BrowserBindingHash = null,
    string? ApiTxNonceHash = null
);
