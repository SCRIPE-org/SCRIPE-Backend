using Identity.Application.DTOs.Admin;

namespace Identity.Application.DTOs.Account;

/// <summary>
/// Response DTO for Page 5: /account/governance (Roles, Effective Permissions &amp; Access Scope).
/// </summary>
/// <param name="IsSuperAdmin">Whether the administrator holds SuperAdmin privilege.</param>
/// <param name="IsProtected">Whether the account is protected from deletion or demotion.</param>
/// <param name="IsVacationDelegationEnabled">Whether vacation authority delegation is enabled.</param>
/// <param name="ActiveTenantName">Active tenant display name.</param>
/// <param name="ActiveBranchName">Active branch display name.</param>
/// <param name="AllowedBranches">Branch names the administrator is authorized to access.</param>
/// <param name="AssignedRoles">Roles assigned to the administrator.</param>
/// <param name="EffectivePermissions">Resolved effective permissions with provenance metadata.</param>
/// <param name="SimulatablePersonas">Available role personas for RBAC inspection preview.</param>
/// <param name="Delegations">Authority delegation records created by or granted to the administrator.</param>
/// <param name="RestrictedFields">Field-level restrictions grouped by permission code.</param>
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
