namespace API.Controllers;

/// <summary>
/// Request DTO for starting a federated external-account link flow.
/// </summary>
/// <param name="IdentityProviderId">Encrypted identity provider id (from <c>availableSsoProviders[].encryptedId</c>).</param>
/// <param name="RedirectUri">Optional absolute frontend return URL (validated server-side against allowed origins).</param>
public sealed record InitiateExternalLinkRequest(
    string IdentityProviderId,
    string? RedirectUri = null
);
