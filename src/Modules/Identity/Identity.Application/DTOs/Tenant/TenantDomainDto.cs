using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for a tenant domain.
/// </summary>
public sealed record TenantDomainResponse(
    string Id,
    string Domain,
    string Type,
    bool IsPrimary,
    bool IsVerified,
    string? VerificationToken,
    DateTime? VerifiedAt,
    DateTime CreatedAt
);

/// <summary>
/// Wrapper for GET /domains response — includes config metadata for the UI.
/// </summary>
public sealed record TenantDomainsListResponse(
    IReadOnlyList<TenantDomainResponse> Domains,
    string CnameTarget,
    string VerificationPrefix
);

/// <summary>
/// Request DTO for adding a custom domain.
/// </summary>
public sealed record AddTenantDomainRequest(
    [Required] [MaxLength(253)] string Domain
);
