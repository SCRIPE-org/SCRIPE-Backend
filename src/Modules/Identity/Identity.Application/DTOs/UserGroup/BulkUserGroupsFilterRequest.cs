namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Defines utility methods and parameters for the Bulk User Groups Filter Request component within the identity, billing, or system layers.
/// </summary>
public sealed record BulkUserGroupsFilterRequest(
    string? TenantId = null,
    string? Search = null,
    bool? IsActive = null,
    bool CascadeAdmins = false
);
