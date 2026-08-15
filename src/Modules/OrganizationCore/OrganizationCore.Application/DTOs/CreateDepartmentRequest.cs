using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Create department request DTO
/// </summary>
public sealed class CreateDepartmentRequest
{
    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;

    [Required]

    public string BranchId { get; set; } = null!;


    public string? ParentDepartmentId { get; set; }

}