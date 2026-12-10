using Core.Application.Authorization;

namespace Identity.Application.DTOs.Auth;

/// <summary>
/// Data model containing all extracted token generation data from admin roles.
/// Used by IAdminSecurityService to centralize token data extraction.
/// </summary>
public sealed record TokenGenerationModel(
    List<string> Roles,
    List<string> Permissions,
    Guid? TenantId,
    string? HierarchyPath,
    Dictionary<string, List<string>> RestrictedFields,
    Dictionary<string, string> PermissionScopes,
    bool IsSystemProtectedAdmin,
    Dictionary<string, string>? PermissionRecordScopes = null,
    IReadOnlyList<BoundGrant>? BoundGrants = null
);
