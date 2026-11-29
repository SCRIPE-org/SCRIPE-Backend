namespace Identity.Application.DTOs.Account;

/// <summary>
/// Connected Enterprise SSO Identity Provider item in /account/integrations.
/// </summary>
/// <param name="ProviderId">Unique identifier of the identity provider.</param>
/// <param name="ProviderName">Display name of the identity provider.</param>
/// <param name="ProtocolType">Federation protocol type (<c>OIDC</c>, <c>SAML</c>, etc.).</param>
/// <param name="IsConnected">Whether the administrator's account is linked to this provider.</param>
/// <param name="ExternalSubjectId">Linked external subject identifier, if connected.</param>
/// <param name="ExternalEmail">Linked external email address, if connected.</param>
/// <param name="ConnectedAtUtc">UTC timestamp when the link was established.</param>
public sealed record AccountSsoLinkDto(
    string ProviderId,
    string ProviderName,
    string ProtocolType,
    bool IsConnected,
    string? ExternalSubjectId,
    string? ExternalEmail,
    DateTime? ConnectedAtUtc
);
