namespace Identity.Application.DTOs.IdentityContext;

/// <summary>Identity context response DTOs â€” actor context, scope grants, memberships, devices.</summary>

/// <summary>
/// Represents the ActorContextResponse type.
/// </summary>
public sealed record ActorContextResponse(
    string AdminId,
    string? HomeTenantId,
    string? EffectiveTenantId,
    bool IsSystemProtectedAdmin,
    bool IsSuperAdmin,
    string? TenantHierarchyPath
);

/// <summary>
/// Represents the EffectiveScopeResponse type.
/// </summary>
public sealed record EffectiveScopeResponse(string PermissionCode, string Scope);

/// <summary>
/// Represents the TenantMembershipResponse type.
/// </summary>
public sealed record TenantMembershipResponse(
    string Id,
    string MemberTenantId,
    string? EffectiveRoleCode,
    DateTime GrantedAt,
    DateTime? ExpiresAt
);

/// <summary>
/// Represents the ScopeGrantResponse type.
/// </summary>
public sealed record ScopeGrantResponse(
    string Id,
    string PermissionResource,
    string PermissionAction,
    string Scope,
    string? Reason,
    DateTime GrantedAt,
    DateTime? ExpiresAt,
    bool IsRevoked
);

/// <summary>
/// Represents the DeviceRegistrationResponse type.
/// </summary>
public sealed record DeviceRegistrationResponse(
    string Id,
    string DeviceIdentifier,
    string? DeviceName,
    string? Platform,
    DateTime RegisteredAt,
    DateTime LastSeenAt,
    bool IsRevoked
);
