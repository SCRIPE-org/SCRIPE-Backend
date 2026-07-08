using System.ComponentModel.DataAnnotations;

namespace Media.Application.DTOs;

/// <summary>
      /// Request DTO for creating a medias
      /// </summary>
public sealed record CreateMediasRequest(
[Required] [MaxLength(200)] string Name,
[MaxLength(500)] string? Description
);