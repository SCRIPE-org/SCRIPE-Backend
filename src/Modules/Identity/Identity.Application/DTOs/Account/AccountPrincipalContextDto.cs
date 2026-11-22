namespace Identity.Application.DTOs.Account;

/// <summary>
/// Canonical principal boundary distinguishing Platform Sovereign Control Plane administrators
/// from scoped commercial Organization/Tenant administrators.
/// </summary>
public sealed record AccountPrincipalContextDto(
    string PrincipalKind,
    bool IsSuperAdmin,
    string ControlPlaneLabel,
    string? ActiveTenantId,
    string? ActiveTenantName,
    string? ActiveBranchId,
    string? ActiveBranchName,
    bool IsSolePrimaryOwner,
    bool HasStandingRootAuthority,
    IReadOnlyList<AccountBranchOptionDto> AvailableBranches
);
