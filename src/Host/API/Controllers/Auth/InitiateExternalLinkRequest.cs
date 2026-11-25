namespace API.Controllers;

/// <summary>
/// Request DTO for starting a federated external-account link flow.
/// </summary>
/// <param name="IdentityProviderId">Encrypted identity provider id (from <c>availableSsoProviders[].encryptedId</c>).</param>
/// <param name="RedirectUri">Optional absolute frontend return URL (validated server-side against allowed origins).</param>
/// <param name="ReturnOrigin">Optional explicit origin to redirect back to after link completion.</param>
/// <param name="ReturnPath">Optional sanitized relative return path (defaults to <c>/account/security</c>).</param>
public sealed record InitiateExternalLinkRequest(
    string IdentityProviderId,
    string? RedirectUri = null,
    string? ReturnOrigin = null,
    string? ReturnPath = null
);
