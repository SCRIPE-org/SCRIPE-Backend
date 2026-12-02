using System.ComponentModel.DataAnnotations;

namespace OrganizationCore.Application.DTOs;

/// <summary>
/// Update department request DTO
/// </summary>
public sealed class UpdateDepartmentRequest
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

    public bool? IsActive { get; set; }

    /// <summary>
    /// Concurrency token for optimistic concurrency control.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
