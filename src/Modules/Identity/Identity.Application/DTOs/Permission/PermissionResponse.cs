namespace Identity.Application.DTOs.Permission;

/// <summary>
/// Response DTO for permission details (GET)
/// </summary>
public sealed record PermissionResponse(
    string Id,
    string Resource,
    string Action,
    string Code,
    string DefaultScope,
    string? Description,
    string? NameEn,
    string? NameAr,
    string? Category,
    int DisplayOrder
);
