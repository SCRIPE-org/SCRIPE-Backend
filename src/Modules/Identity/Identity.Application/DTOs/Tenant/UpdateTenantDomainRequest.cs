using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Request DTO for updating a domain redirect configuration.
/// </summary>
public sealed record UpdateTenantDomainRequest(
    byte[] RowVersion,
    [MaxLength(253)] string? RedirectTo = null,
    int? RedirectStatusCode = null
);
