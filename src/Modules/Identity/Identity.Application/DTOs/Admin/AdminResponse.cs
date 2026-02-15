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
    string? Email,
    string? ProfileImageUrl,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? Notes,
    IReadOnlyList<AdminRoleResponse> Roles,
    /// <summary>
    /// Flattened list of all effective permission codes (e.g., "admins.create", "reports.print").
    /// This is the union of all permissions from all active roles assigned to this admin.
    /// </summary>
    IReadOnlyList<string> Permissions,
    string? TenantId,
    string? TenantName,
    bool IsSuperAdmin,
    bool IsProtected,
    bool IsTwoFactorEnabled = false,
    int? BackupCodesRemaining = null,
    bool IsPasswordExpired = false,
    int? DaysUntilPasswordExpiry = null,
    DateTime? PasswordLastChanged = null
);
