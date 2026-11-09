using System.ComponentModel.DataAnnotations;

namespace Media.Application.DTOs;

/// <summary>
/// Request DTO for updating a medias
/// </summary>
public sealed record UpdateMediasRequest(
    [Required] [MaxLength(200)] string Name,
    [MaxLength(500)] string? Description,
    bool? IsActive
)
{
    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
