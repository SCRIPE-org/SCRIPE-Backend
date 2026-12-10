namespace CRM.Application.DTOs.Workflows;

/// <summary>
/// Parsed CRM pipeline workflow role definition (<c>pipe_role:*</c>) loaded from
/// <c>CrmTenantSettings.CustomFieldsConfigJson.crmRoles</c>.
/// </summary>
public sealed record CrmWorkflowRoleDefinition(
    string Key,
    string NameEn,
    string NameAr,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> MemberNames,
    IReadOnlyList<Guid> MemberUserIds,
    IReadOnlyList<string> IdentityRoleCodes,
    decimal? MaxApprovalThresholdAmount,
    string? BackupRoleKey,
    IReadOnlyList<Guid>? MemberTeamIds = null
);
