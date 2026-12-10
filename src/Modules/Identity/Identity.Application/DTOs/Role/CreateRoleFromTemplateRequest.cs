namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request payload for creating a tenant-scoped role from a curated enterprise role template.
/// </summary>
public sealed record CreateRoleFromTemplateRequest(
    string TemplateKey,
    string? NameEn = null,
    string? NameAr = null,
    string? Code = null,
    string? DescriptionEn = null,
    string? DescriptionAr = null,
    string? TenantId = null,
    int Priority = 0
);
