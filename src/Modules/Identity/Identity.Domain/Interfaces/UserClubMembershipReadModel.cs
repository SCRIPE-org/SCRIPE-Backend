namespace Identity.Domain.Interfaces;

/// <summary>
/// Read-only projection of an Administrator's Tenant/Branch membership.
/// </summary>
public sealed record UserClubMembershipReadModel(
    Guid MembershipId,
    Guid TenantId,
    string TenantName,
    string? TenantSlug,
    string? EditionName,
    string RoleTitle,
    bool IsPrimary,
    DateTime JoinedAtUtc
);
