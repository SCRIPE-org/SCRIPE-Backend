namespace API.Controllers;

/// <summary>
/// Request DTO for redeeming a SAML single-use exchange code.
/// </summary>
public sealed record SamlCallbackRequest(string Code, string State);
