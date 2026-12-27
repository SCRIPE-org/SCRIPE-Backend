namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Lightweight DTO for user's group membership (used in user detail).
/// </summary>
public sealed record UserGroupMembershipResponse(
    string GroupId,
    string GroupName,
    string GroupCode
);
