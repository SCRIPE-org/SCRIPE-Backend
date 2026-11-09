using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Module & Feature capability state in the 3-State Allowed Modules Matrix.
/// AccessState: "AllowedAndActive" | "OrgOwnsRequestRole" | "LockedUpgradeRequired"
/// </summary>
public sealed record AccountModuleCapabilityDto(
    string CapabilityCode,
    string ModuleName,
    string DisplayName,
    string Category,
    string AccessState,
    string? RequiredEditionName,
    string? RequiredPermissionCode
);

/// <summary>
/// Live Tenant/Organization resource quota gauge item (-1 Limit = Unlimited ∞).
/// </summary>
public sealed record AccountQuotaUtilizationDto(
    string QuotaCode,
    string DisplayName,
    int CurrentUsage,
    int Limit,
    bool IsUnlimited,
    string UnitLabel
);

/// <summary>
/// Response DTO for Page 6: /account/plan (Organization Plan, Entitlements & Quotas).
/// </summary>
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
    string SupportVerificationPin,
    DateTime SupportPinExpiresAtUtc,
    IReadOnlyList<AccountModuleCapabilityDto> Capabilities,
    IReadOnlyList<AccountQuotaUtilizationDto> Quotas
);

/// <summary>
/// Request payload for POST /api/v1/account/plan/actions (e.g. RotateSupportPin, RequestRoleAccess, RequestEditionUpgrade).
/// </summary>
public sealed record CreateAccountPlanActionRequest(
    [Required] [MaxLength(64)] string ActionType,
    [MaxLength(128)] string? TargetCode = null,
    [MaxLength(500)] string? Notes = null
);
