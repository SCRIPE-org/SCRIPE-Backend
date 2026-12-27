namespace Identity.Application.DTOs.Account;

/// <summary>
/// Multi-Tenant / Branch membership item for an Enterprise Operator.
/// </summary>
/// <param name="MembershipId">Unique identifier of the membership record.</param>
/// <param name="TenantId">Identifier of the associated tenant or organization.</param>
/// <param name="TenantName">Display name of the tenant or club.</param>
/// <param name="TenantSlug">URL-safe slug for the tenant, if configured.</param>
/// <param name="EditionName">Subscription edition assigned to the tenant.</param>
/// <param name="RoleTitle">Primary role title held within the tenant.</param>
/// <param name="IsPrimary">Whether this is the operator's primary home tenant.</param>
/// <param name="JoinedAtUtc">UTC timestamp when the operator joined the tenant.</param>
public sealed record AccountClubMembershipDto(
    string MembershipId,
    string TenantId,
    string TenantName,
    string? TenantSlug,
    string? EditionName,
    string RoleTitle,
    bool IsPrimary,
    DateTime JoinedAtUtc
);
