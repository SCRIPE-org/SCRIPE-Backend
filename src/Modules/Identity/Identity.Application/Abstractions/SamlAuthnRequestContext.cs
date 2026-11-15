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
    /// Gets or sets the SAML entity ID of the requesting Service Provider.
    /// </summary>
    public string Issuer { get; set; } = string.Empty;
}
