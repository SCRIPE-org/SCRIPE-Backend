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
    bool IsAccountActivated,
    bool MustChangePassword,
    bool IsTwoFactorEnabled = false,
    int? BackupCodesRemaining = null,
    bool IsPasswordExpired = false,
    int? DaysUntilPasswordExpiry = null,
    DateTime? PasswordLastChanged = null,
    /// <summary>
    /// Restricted fields per resource for the current user's role(s).
    /// Key = resource name (e.g. "admins"), Value = list of restricted field names.
    /// Used by the frontend to hide columns in CRUD views.
    /// </summary>
    IReadOnlyDictionary<string, List<string>>? RestrictedFields = null,
    string? StaffCode = null,
    string? Bio = null,
    string? ClubAffiliation = null,
    string? ActiveBranchName = null,
    string? EditionName = null,
    bool IsAvailableForOperations = true,
    int SecurityScore = 85,
    string? CoachingLicensesJson = null,
    string? TacticalPhilosophyJson = null,
    string? AdminSettingsJson = null
);
