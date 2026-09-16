using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Update team request DTO
/// </summary>
public sealed class UpdateTeamRequest
{
    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;

    [Required]

    public string DepartmentId { get; set; } = null!;


    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}