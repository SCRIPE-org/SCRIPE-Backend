using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Create department request DTO
/// </summary>
public sealed class CreateDepartmentRequest
{
    [MaxLength(50)]
    public string? Code { get; set; }

    [MaxLength(200)]
    public string? Name { get; set; }

    [MaxLength(200)]
    public string? NameEn { get; set; }

    [MaxLength(200)]
    public string? NameAr { get; set; }

    [Required]
    public string BranchId { get; set; } = null!;

    public string? ParentDepartmentId { get; set; }

    [MaxLength(500)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}
