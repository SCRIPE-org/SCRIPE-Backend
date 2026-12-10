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
    string? DescriptionEn,
    string? DescriptionAr,
    string? NameEn,
    string? NameAr,
    string? Category,
    int DisplayOrder,
    bool PlatformOnly = false,
    IReadOnlyList<string>? SupportedRecordScopes = null
);
