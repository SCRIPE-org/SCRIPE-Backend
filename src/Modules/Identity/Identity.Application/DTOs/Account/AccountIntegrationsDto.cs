namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 9: /account/integrations (Connected SSO &amp; Personal Access Tokens).
/// </summary>
/// <param name="ConnectedSsoProviders">Enterprise SSO providers configured for linking.</param>
/// <param name="PersonalAccessTokens">Active personal access tokens issued for the administrator.</param>
/// <param name="AvailableScopes">Scope strings permitted when minting new personal access tokens.</param>
/// <param name="ScopeCatalog">Structured scope descriptors permitted for the caller's principal context.</param>
/// <param name="PrincipalKind">Principal classification (<c>PlatformAdmin</c> or <c>TenantUser</c>).</param>
/// <param name="RateLimitTelemetry">Real server rate-limit policy and trailing 1h/24h usage telemetry.</param>
public sealed record AccountIntegrationsDto(
    IReadOnlyList<AccountSsoLinkDto> ConnectedSsoProviders,
    IReadOnlyList<AccountPersonalAccessTokenDto> PersonalAccessTokens,
    IReadOnlyList<string> AvailableScopes,
    IReadOnlyList<AccountPatScopeOptionDto>? ScopeCatalog = null,
    string? PrincipalKind = null,
    AccountIntegrationsRateLimitDto? RateLimitTelemetry = null,
    bool IntegrationsFeatureEnabled = true,
    AccountPatQuotaDto? PatQuota = null
);
