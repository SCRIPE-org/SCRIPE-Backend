using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request DTO for adding a custom domain.
/// </summary>
public sealed record AddTenantDomainRequest(
    [Required] [MaxLength(253)] string Domain,
    [MaxLength(253)] string? RedirectTo = null,
    int? RedirectStatusCode = null
);
