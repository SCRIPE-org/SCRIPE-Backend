namespace Identity.Application.DTOs.Role;

/// <summary>
/// DTO for single permission assignment
/// </summary>
public sealed record PermissionAssignment(
    string PermissionId,
    string? ScopeOverride,
    IReadOnlyList<string>? RestrictedFields,
    string? RecordScope = null
);
