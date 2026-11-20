namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Response DTO for a member in a user group.
/// </summary>
public sealed record UserGroupMemberResponse(
    string AdminId,
    string? FirstName,
    string? LastName,
    string Username,
    string? Email,
    bool IsActive
);
