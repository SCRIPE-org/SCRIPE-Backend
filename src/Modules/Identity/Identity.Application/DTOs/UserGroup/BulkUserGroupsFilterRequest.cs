namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Data transfer object representing a bulk user groups filter request.
/// </summary>
public sealed record BulkUserGroupsFilterRequest(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    bool CascadeAdmins = false
);
