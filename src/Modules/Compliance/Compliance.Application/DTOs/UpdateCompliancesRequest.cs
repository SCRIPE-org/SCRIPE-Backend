using System.ComponentModel.DataAnnotations;

namespace Compliance.Application.DTOs;

/// <summary>
      /// Request DTO for updating a compliances
      /// </summary>
public sealed record UpdateCompliancesRequest(
[Required] [MaxLength(200)] string Name,
[MaxLength(500)] string? Description,
bool? IsActive
);