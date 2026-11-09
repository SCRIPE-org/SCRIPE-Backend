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
    DateTime CreatedAt,
    string? RedirectTo = null,
    int? RedirectStatusCode = null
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
    [Required] [MaxLength(253)] string Domain,
    [MaxLength(253)] string? RedirectTo = null,
    int? RedirectStatusCode = null
);

/// <summary>
/// Request DTO for updating a domain redirect configuration.
/// </summary>
public sealed record UpdateTenantDomainRequest(
    byte[] RowVersion,
    [MaxLength(253)] string? RedirectTo = null,
    int? RedirectStatusCode = null
);
