namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 6: /account/plan (Organization Plan, Entitlements &amp; Quotas).
/// </summary>
/// <param name="IsPlatformSovereign">Whether the caller operates in platform sovereign scope.</param>
/// <param name="EditionId">Active subscription edition identifier.</param>
/// <param name="EditionDisplayName">Active subscription edition display title.</param>
/// <param name="TierTagline">Short tagline describing the active tier.</param>
/// <param name="SubscriptionStatus">Current subscription lifecycle status.</param>
/// <param name="ContractRenewsAtUtc">UTC timestamp when the current contract term renews.</param>
/// <param name="DaysRemainingInTerm">Whole days remaining in the current term.</param>
/// <param name="AssignedSeatType">Seat classification assigned to the administrator.</param>
/// <param name="SlaTierLabel">Support SLA tier classification.</param>
/// <param name="SupportVerificationPin">Rotating verification PIN for support escalation.</param>
/// <param name="SupportPinExpiresAtUtc">UTC timestamp when the support PIN expires or rotates.</param>
/// <param name="Capabilities">Evaluated module and feature capability items.</param>
/// <param name="Quotas">Tenant resource quota utilization gauges.</param>
public sealed record AccountPlanDto(
    bool IsPlatformSovereign,
    string EditionId,
    string EditionDisplayName,
    string TierTagline,
    string SubscriptionStatus,
    DateTime ContractRenewsAtUtc,
    int DaysRemainingInTerm,
    string AssignedSeatType,
    string SlaTierLabel,
    string? SupportVerificationPin,
    DateTime? SupportPinExpiresAtUtc,
    IReadOnlyList<AccountModuleCapabilityDto> Capabilities,
    IReadOnlyList<AccountQuotaUtilizationDto> Quotas,
    AccountPrincipalContextDto? PrincipalContext = null
);
