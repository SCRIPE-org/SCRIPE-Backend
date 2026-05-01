using System.ComponentModel.DataAnnotations;

namespace Compliance.Application.DTOs;

/// <summary>
      /// Request DTO for creating a compliances
      /// </summary>
public sealed record CreateCompliancesRequest(
[Required] [MaxLength(200)] string Name,
[MaxLength(500)] string? Description
);