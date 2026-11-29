namespace Identity.Application.DTOs.IdentityContext;

/// <summary>
/// Represents a tenant membership assignment and its effective role metadata.
/// </summary>
public sealed record TenantMembershipResponse(
    string Id,
    string MemberTenantId,
    string? EffectiveRoleCode,
    DateTime GrantedAt,
    DateTime? ExpiresAt
);
