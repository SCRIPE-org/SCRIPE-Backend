namespace Identity.Application.DTOs.Account;

/// <summary>
/// Tenant edition-driven and platform feature availability flags for Account Console gating.
/// </summary>
/// <param name="IntegrationsEnabled">Whether Personal Access Tokens and Integration controls are available.</param>
/// <param name="TwoFactorEnabled">Whether TOTP two-factor authentication management is available.</param>
/// <param name="ExternalSsoEnabled">Whether external Enterprise SSO/OIDC linking is available.</param>
/// <param name="VacationDelegationEnabled">Whether governance vacation delegation workflows are available.</param>
/// <param name="PlanAndQuotasEnabled">Whether commercial tenant plan and resource quota surfaces apply.</param>
public sealed record AccountFeatureFlagsDto(
    bool IntegrationsEnabled,
    bool TwoFactorEnabled,
    bool ExternalSsoEnabled,
    bool VacationDelegationEnabled,
    bool PlanAndQuotasEnabled
);
