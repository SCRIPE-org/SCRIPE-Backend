namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Response DTO for admin list (GET list)
/// </summary>
public sealed record AdminListResponse(
    string Id,
    string Username,
    string? FirstName,
    string? LastName,
    bool IsActive,
    DateTime? LastLoginAt,
    string? TenantId,
    string? TenantName,
    bool IsSuperAdmin
);
