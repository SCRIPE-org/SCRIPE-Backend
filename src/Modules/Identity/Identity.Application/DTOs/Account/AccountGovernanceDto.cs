using System.ComponentModel.DataAnnotations;
using Identity.Application.DTOs.Admin;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Effective permission item with provenance trace ("Why do I have access?").
/// </summary>
public sealed record AccountEffectivePermissionDto(
    string Code,
    string Module,
    string Resource,
    string Action,
    string GrantedByRole,
    string ScopeBadge,
    string ProvenanceChain
);

/// <summary>
/// Role persona simulation preview for the RBAC inspector.
/// </summary>
public sealed record AccountRolePersonaOptionDto(
    string RoleId,
    string RoleName,
    string? Description,
    bool IsSystemRole,
    int PermissionCount,
    IReadOnlyList<string> SamplePermissions
);

/// <summary>
/// Time-bounded authority delegation record (feature-flagged in UI).
/// </summary>
public sealed record AccountDelegationItemDto(
    string Id,
    string GrantorAdminId,
    string GrantorName,
    string DelegateAdminId,
    string DelegateName,
    IReadOnlyList<string> DelegatedPermissions,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string Status,
    string? Justification
);

/// <summary>
/// Response DTO for Page 5: /account/governance (Roles, Effective Permissions & Access Scope).
/// </summary>
public sealed record AccountGovernanceDto(
    bool IsSuperAdmin,
    bool IsProtected,
    bool IsVacationDelegationEnabled,
    string? ActiveTenantName,
    string? ActiveBranchName,
    IReadOnlyList<string> AllowedBranches,
    IReadOnlyList<AdminRoleResponse> AssignedRoles,
    IReadOnlyList<AccountEffectivePermissionDto> EffectivePermissions,
    IReadOnlyList<AccountRolePersonaOptionDto> SimulatablePersonas,
    IReadOnlyList<AccountDelegationItemDto> Delegations,
    IReadOnlyDictionary<string, List<string>>? RestrictedFields
);

/// <summary>
/// Request payload for POST /api/v1/account/governance/actions.
/// </summary>
public sealed record CreateAccountGovernanceActionRequest(
    [Required] [MaxLength(32)] string ActionType,
    [MaxLength(128)] string? TargetDelegateEmailOrId = null,
    IReadOnlyList<string>? Permissions = null,
    DateTime? StartsAtUtc = null,
    DateTime? EndsAtUtc = null,
    [MaxLength(500)] string? Justification = null
);
