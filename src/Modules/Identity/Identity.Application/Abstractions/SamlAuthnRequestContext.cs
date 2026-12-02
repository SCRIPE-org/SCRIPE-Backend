namespace Identity.Application.Abstractions;

/// <summary>
/// Parsed validation context for an incoming SAML AuthnRequest.
/// </summary>
public class SamlAuthnRequestContext
{
    /// <summary>
    /// Gets or sets the unique AuthnRequest identifier.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the optional SAML relay state passed by the Service Provider.
    /// </summary>
    public string? RelayState { get; set; }

    /// <summary>
    /// Gets or sets the SAML entity ID of the requesting Service Provider (verified against the registered application).
    /// </summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the AssertionConsumerServiceURL requested by the SP, if any. When present it has already been
    /// verified to equal the registered ACS URL; the assertion is always posted to the registered URL.
    /// </summary>
    public string? RequestedAcsUrl { get; set; }
}
