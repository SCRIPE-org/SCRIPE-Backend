namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Response DTO for a restriction in a user group.
/// </summary>
public sealed record UserGroupRestrictionResponse(
    string PermissionCode,
    IReadOnlyList<string> RestrictedFields
);
