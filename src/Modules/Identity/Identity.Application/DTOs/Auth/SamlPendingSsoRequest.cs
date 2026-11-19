namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Server-side stash of an IdP-side SAML AuthnRequest received by <c>/saml/sso</c> through the POST binding while the browser
/// had no <c>OidcSession</c> cookie yet. A POST body cannot survive the login redirect chain, so the payload is cached under an
/// unguessable single-use handle and the browser returns to <c>/saml/sso?resume={handle}</c> after sign-in.
/// </summary>
public sealed class SamlPendingSsoRequest
{
    /// <summary>Gets or sets the raw Base64 <c>SAMLRequest</c> form value.</summary>
    public string SamlRequest { get; set; } = string.Empty;

    /// <summary>Gets or sets the optional <c>RelayState</c> form value.</summary>
    public string? RelayState { get; set; }

    /// <summary>Gets or sets the validated SP entity id the request was addressed from.</summary>
    public string Issuer { get; set; } = string.Empty;
}
