namespace Identity.Application.DTOs.Account;

/// <summary>
/// Module &amp; Feature capability state in the 3-State Allowed Modules Matrix.
/// AccessState: "AllowedAndActive" | "OrgOwnsRequestRole" | "LockedUpgradeRequired".
/// </summary>
/// <param name="CapabilityCode">Canonical feature capability code.</param>
/// <param name="ModuleName">Owning module name.</param>
/// <param name="DisplayName">Human-readable capability display name.</param>
/// <param name="Category">Capability grouping category.</param>
/// <param name="AccessState">Three-state entitlement and permission evaluation outcome.</param>
/// <param name="RequiredEditionName">Minimum subscription edition required when locked.</param>
/// <param name="RequiredPermissionCode">Permission code needed when role access must be requested.</param>
public sealed record AccountModuleCapabilityDto(
    string CapabilityCode,
    string ModuleName,
    string DisplayName,
    string Category,
    string AccessState,
    string? RequiredEditionName,
    string? RequiredPermissionCode
);
