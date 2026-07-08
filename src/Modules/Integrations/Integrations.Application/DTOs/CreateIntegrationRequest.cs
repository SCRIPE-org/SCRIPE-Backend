using System.ComponentModel.DataAnnotations;

namespace Integrations.Application.DTOs;

/// <summary>
      /// Request DTO for creating a integration
      /// </summary>
public sealed record CreateIntegrationRequest(
[Required] [MaxLength(200)] string Name,
[MaxLength(500)] string? Description
);