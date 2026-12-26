namespace Identity.Application.DTOs.IdentityContext;

/// <summary>
/// Response DTO containing the authenticated actor context, home/effective tenants, and privilege flags.
/// </summary>
public sealed record ActorContextResponse(
    string UserId,
    string? HomeTenantId,
    string? EffectiveTenantId,
    bool IsSystemProtectedAdmin,
    bool IsSuperAdmin,
    string? TenantHierarchyPath
);
