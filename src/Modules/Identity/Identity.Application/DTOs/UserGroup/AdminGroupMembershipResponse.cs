namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Lightweight DTO for admin's group membership (used in admin detail).
/// </summary>
public sealed record AdminGroupMembershipResponse(
    string GroupId,
    string GroupName,
    string GroupCode
);
