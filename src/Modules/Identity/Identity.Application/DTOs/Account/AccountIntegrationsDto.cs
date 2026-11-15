namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 9: /account/integrations (Connected SSO &amp; Personal Access Tokens).
/// </summary>
/// <param name="ConnectedSsoProviders">Enterprise SSO providers configured for linking.</param>
/// <param name="PersonalAccessTokens">Active personal access tokens issued for the administrator.</param>
/// <param name="AvailableScopes">Scope strings permitted when minting new personal access tokens.</param>
public sealed record AccountIntegrationsDto(
    IReadOnlyList<AccountSsoLinkDto> ConnectedSsoProviders,
    IReadOnlyList<AccountPersonalAccessTokenDto> PersonalAccessTokens,
    IReadOnlyList<string> AvailableScopes
);
