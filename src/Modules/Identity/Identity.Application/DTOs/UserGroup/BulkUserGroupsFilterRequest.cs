namespace Identity.Application.DTOs.UserGroup;

public sealed record BulkUserGroupsFilterRequest(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    bool CascadeAdmins = false
);
