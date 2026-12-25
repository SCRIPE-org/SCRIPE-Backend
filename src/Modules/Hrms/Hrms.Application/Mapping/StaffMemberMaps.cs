using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat StaffMember projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class StaffMemberModel
{
    public string Id { get; set; } = string.Empty;
    public string? IdentityUserId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? JobTitle { get; set; }
    public DateTime HireDate { get; set; }
    public string? HomeBranchId { get; set; }
    public string? PrimaryDepartmentId { get; set; }
    public IReadOnlyList<string> AdditionalDepartmentIds { get; set; } = [];
    public string? JobDefinitionId { get; set; }
    public string? JobGradeId { get; set; }
    public string? DirectManagerId { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public DateTime? EndDate { get; set; }
    public string? TerminationReason { get; set; }
    public string? TerminationNotes { get; set; }
    public DateTime? ProbationStartDate { get; set; }
    public DateTime? ProbationEndDate { get; set; }
    public string? ProbationOutcome { get; set; }
    public string? ProbationNotes { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="StaffMember"/> records.
/// </summary>
public sealed class StaffMemberDto
{
    public string Id { get; set; } = string.Empty;
    public string? IdentityUserId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? JobTitle { get; set; }

    [AstraValueConverter(typeof(StaffMemberMaps), nameof(StaffMemberMaps.IdentityDateTime))]
    public DateTime HireDate { get; set; }

    public string? HomeBranchId { get; set; }
    public string? PrimaryDepartmentId { get; set; }
    public string? JobDefinitionId { get; set; }
    public string? JobGradeId { get; set; }
    public string? DirectManagerId { get; set; }
    public string Status { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(StaffMemberMaps), nameof(StaffMemberMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(StaffMemberMaps), nameof(StaffMemberMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }

    [AstraValueConverter(typeof(StaffMemberMaps), nameof(StaffMemberMaps.IdentityNullableDateTime))]
    public DateTime? EndDate { get; set; }

    public string? TerminationReason { get; set; }
    public string? TerminationNotes { get; set; }

    [AstraValueConverter(typeof(StaffMemberMaps), nameof(StaffMemberMaps.IdentityNullableDateTime))]
    public DateTime? ProbationStartDate { get; set; }

    [AstraValueConverter(typeof(StaffMemberMaps), nameof(StaffMemberMaps.IdentityNullableDateTime))]
    public DateTime? ProbationEndDate { get; set; }

    public string? ProbationOutcome { get; set; }
    public string? ProbationNotes { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="StaffMember"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class StaffMemberMaps
{
    /// <summary>Maps a <see cref="StaffMemberModel"/> to a <see cref="StaffMemberDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial StaffMemberDto ToDto(this StaffMemberModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="StaffMember"/> entity into a flat <see cref="StaffMemberModel"/>.</summary>
    public static StaffMemberModel ToModel(this StaffMember entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new StaffMemberModel
        {
            Id = ids.Encrypt(entity.Id),
            IdentityUserId = entity.IdentityUserId.HasValue
                ? ids.Encrypt(entity.IdentityUserId.Value)
                : null,
            EmployeeCode = entity.EmployeeCode,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            FullName = entity.FullName,
            Email = entity.Email,
            Phone = entity.Phone,
            JobTitle = entity.JobTitle,
            HireDate = entity.HireDate,
            HomeBranchId = entity.HomeBranchId.HasValue
                ? ids.Encrypt(entity.HomeBranchId.Value)
                : null,
            PrimaryDepartmentId = entity.PrimaryDepartmentId.HasValue
                ? ids.Encrypt(entity.PrimaryDepartmentId.Value)
                : null,
            AdditionalDepartmentIds = entity
                .AdditionalDepartmentIds.Select(id => ids.Encrypt(id))
                .ToList(),
            JobDefinitionId = entity.JobDefinitionId.HasValue
                ? ids.Encrypt(entity.JobDefinitionId.Value)
                : null,
            JobGradeId = entity.JobGradeId.HasValue ? ids.Encrypt(entity.JobGradeId.Value) : null,
            DirectManagerId = entity.DirectManagerId.HasValue
                ? ids.Encrypt(entity.DirectManagerId.Value)
                : null,
            Status = entity.Status.ToString(),
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            EndDate = entity.EndDate,
            TerminationReason = entity.TerminationReason,
            TerminationNotes = entity.TerminationNotes,
            ProbationStartDate = entity.ProbationStartDate,
            ProbationEndDate = entity.ProbationEndDate,
            ProbationOutcome = entity.ProbationOutcome?.ToString(),
            ProbationNotes = entity.ProbationNotes,
        };
    }

    /// <summary>Maps a <see cref="StaffMember"/> entity to <see cref="StaffMemberResponse"/> via <see cref="ToDto"/>.</summary>
    public static StaffMemberResponse ToResponse(this StaffMember entity, SecureIdMapper ids)
    {
        var model = entity.ToModel(ids);
        var dto = model.ToDto();
        return new StaffMemberResponse(
            dto.Id,
            dto.IdentityUserId,
            dto.EmployeeCode,
            dto.FirstName,
            dto.LastName,
            dto.Email,
            dto.Phone,
            dto.JobTitle,
            dto.HireDate,
            dto.HomeBranchId,
            dto.PrimaryDepartmentId,
            model.AdditionalDepartmentIds,
            dto.JobDefinitionId,
            dto.JobGradeId,
            dto.DirectManagerId,
            dto.Status,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.EndDate,
            dto.TerminationReason,
            dto.TerminationNotes,
            dto.ProbationStartDate,
            dto.ProbationEndDate,
            dto.ProbationOutcome,
            dto.ProbationNotes,
            FullName: dto.FullName
        );
    }

    /// <summary>Maps a <see cref="StaffMember"/> entity to <see cref="StaffMemberListResponse"/> via <see cref="ToDto"/>.</summary>
    public static StaffMemberListResponse ToListResponse(
        this StaffMember entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new StaffMemberListResponse(
            dto.Id,
            dto.IdentityUserId,
            dto.EmployeeCode,
            dto.FirstName,
            dto.LastName,
            dto.Email,
            dto.Phone,
            dto.JobTitle,
            dto.HireDate,
            dto.HomeBranchId,
            dto.PrimaryDepartmentId,
            dto.JobDefinitionId,
            dto.JobGradeId,
            dto.DirectManagerId,
            dto.Status,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.EndDate,
            FullName: dto.FullName,
            ProbationStartDate: dto.ProbationStartDate,
            ProbationEndDate: dto.ProbationEndDate,
            ProbationOutcome: dto.ProbationOutcome
        );
    }
}
