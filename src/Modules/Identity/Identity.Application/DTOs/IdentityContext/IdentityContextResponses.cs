namespace Identity.Application.DTOs.IdentityContext;

/// <summary>Identity context response DTOs — actor context, scope grants, memberships, devices.</summary>

public sealed record ActorContextResponse(
    string AdminId,
    string? HomeTenantId,
    string? EffectiveTenantId,
    bool IsSystemProtectedAdmin,
    bool IsSuperAdmin,
    string? TenantHierarchyPath
);

public sealed record EffectiveScopeResponse(string PermissionCode, string Scope);

public sealed record TenantMembershipResponse(
    string Id,
    string MemberTenantId,
    string? EffectiveRoleCode,
    DateTime GrantedAt,
    DateTime? ExpiresAt
);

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

public sealed record DeviceRegistrationResponse(
    string Id,
    string DeviceIdentifier,
    string? DeviceName,
    string? Platform,
    DateTime RegisteredAt,
    DateTime LastSeenAt,
    bool IsRevoked
);
