namespace Identity.Application.DTOs.User;

/// <summary>
/// Response DTO for user list (GET list)
/// </summary>
public sealed record UserListResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? Email,
    bool IsActive
);
