using System.ComponentModel.DataAnnotations;
using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

/// <summary>
/// Create staffMember (Quick Add Employee) request DTO
/// </summary>
public sealed class CreateStaffMemberRequest
{
    [MaxLength(300)]
    public string? FullName { get; set; }

    [MaxLength(200)]
    public string? FirstName { get; set; }

    [MaxLength(200)]
    public string? LastName { get; set; }

    [MaxLength(50)]
    public string? EmployeeCode { get; set; }

    [MaxLength(320)]
    public string? Email { get; set; }

    [MaxLength(50)]
    public string? Phone { get; set; }

    [MaxLength(200)]
    public string? JobTitle { get; set; }

    public DateTime? HireDate { get; set; }

    public string? HomeBranchId { get; set; }

    public string? PrimaryDepartmentId { get; set; }

    public List<string>? AdditionalDepartmentIds { get; set; }

    public string? JobDefinitionId { get; set; }

    public string? JobGradeId { get; set; }

    public string? DirectManagerId { get; set; }

    public string? IdentityUserId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime? ProbationStartDate { get; set; }

    public DateTime? ProbationEndDate { get; set; }

    public WorkerCategory? WorkerCategory { get; set; }

    [MaxLength(120)]
    public string? TradeSpecialty { get; set; }

    [MaxLength(150)]
    public string? SubcontractorName { get; set; }

    [MaxLength(80)]
    public string? SubcontractReference { get; set; }

    public bool? IsSubjectToSocialInsurance { get; set; }
}
