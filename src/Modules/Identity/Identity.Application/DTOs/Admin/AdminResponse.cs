namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Response DTO for admin details (GET)
/// </summary>
public sealed record AdminResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    string? PhoneNumber,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? Notes,
    IReadOnlyList<AdminRoleResponse> Roles
);
