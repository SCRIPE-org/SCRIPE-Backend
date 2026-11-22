namespace CRM.Application.DTOs.Catalogs;

/// <summary>
/// Server-authoritative CRM workflow &amp; governance catalog DTO (`GET /api/v1/crm/settings/governance-catalog`).
/// </summary>
public sealed record CrmGovernanceCatalogDto(
    IReadOnlyList<CrmRuleCatalogTemplateDto> RuleCatalog,
    IReadOnlyList<CrmRecordPrincipalDto> RecordPrincipals,
    IReadOnlyList<CrmScopedPermissionOptionDto> ScopedPermissions,
    IReadOnlyList<CrmWorkflowSystemFieldDto> SystemFields,
    IReadOnlyList<CrmRuleOperatorOptionDto> RuleOperators,
    IReadOnlyList<CrmScopedRoleCatalogItemDto> DefaultScopedRoles,
    IReadOnlyList<CrmBuyingCommitteeRoleOptionDto> DefaultBuyingCommitteeRoles
);
