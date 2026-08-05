using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Create businessUnit request DTO
/// </summary>
public sealed class CreateBusinessUnitRequest
{
    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;

    [Required]

    public string LegalEntityId { get; set; } = null!;


    public string? ParentBusinessUnitId { get; set; }

}