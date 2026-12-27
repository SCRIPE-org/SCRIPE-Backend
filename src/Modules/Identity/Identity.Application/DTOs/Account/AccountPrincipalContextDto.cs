namespace Identity.Application.DTOs.Account;

/// <summary>
/// Canonical principal boundary distinguishing Platform Sovereign Control Plane operators
/// from scoped commercial Organization/Tenant operators.
/// </summary>
public sealed record AccountPrincipalContextDto(
    string PrincipalKind,
    bool IsSuperUser,
    string ControlPlaneLabel,
    string? ActiveTenantId,
    string? ActiveTenantName,
    string? ActiveBranchId,
    string? ActiveBranchName,
    bool IsSolePrimaryOwner,
    bool HasStandingRootAuthority,
    IReadOnlyList<AccountBranchOptionDto> AvailableBranches
);
