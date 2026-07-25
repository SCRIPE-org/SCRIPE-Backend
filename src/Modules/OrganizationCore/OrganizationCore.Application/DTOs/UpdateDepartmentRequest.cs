using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Update department request DTO
/// </summary>
public sealed class UpdateDepartmentRequest
{
    [Required]

    [MaxLength(200)]

    public string Name { get; set; } = null!;

    [Required]

    public Guid BranchId { get; set; }


    public Guid? ParentDepartmentId { get; set; }

}