using System.ComponentModel.DataAnnotations;

namespace Integrations.Application.DTOs;

/// <summary>
      /// Request DTO for updating a integration
      /// </summary>
public sealed record UpdateIntegrationRequest(
[Required] [MaxLength(200)] string Name,
[MaxLength(500)] string? Description,
bool? IsActive
);