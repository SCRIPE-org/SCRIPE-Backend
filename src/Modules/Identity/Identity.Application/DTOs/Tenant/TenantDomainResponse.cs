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
    int? RedirectStatusCode = null,
    byte[]? RowVersion = null
);
