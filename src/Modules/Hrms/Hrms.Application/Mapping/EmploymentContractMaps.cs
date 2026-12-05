using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat EmploymentContract projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class EmploymentContractModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string ContractNumber { get; set; } = string.Empty;
    public string ContractType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public DateTime? SignedDate { get; set; }
    public string? JobTitle { get; set; }
    public string? JobGradeId { get; set; }
    public string? LegalEmployerName { get; set; }
    public decimal? WorkingHoursPerWeek { get; set; }
    public int? NoticePeriodDays { get; set; }
    public decimal? BaseSalary { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string? DocumentMediaId { get; set; }
    public string? DocumentFileName { get; set; }
    public string? Notes { get; set; }
    public string? PreviousContractId { get; set; }
    public string? AmendmentReason { get; set; }
    public bool IsActive { get; set; }
    public bool ExpiringSoon { get; set; }
    public bool IsExpired { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="EmploymentContract"/>.
/// </summary>
public sealed class EmploymentContractDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string ContractNumber { get; set; } = string.Empty;
    public string ContractType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(EmploymentContractMaps),
        nameof(EmploymentContractMaps.IdentityDateTime)
    )]
    public DateTime StartDate { get; set; }

    [AstraValueConverter(
        typeof(EmploymentContractMaps),
        nameof(EmploymentContractMaps.IdentityNullableDateTime)
    )]
    public DateTime? EndDate { get; set; }

    [AstraValueConverter(
        typeof(EmploymentContractMaps),
        nameof(EmploymentContractMaps.IdentityNullableDateTime)
    )]
    public DateTime? SignedDate { get; set; }

    public string? JobTitle { get; set; }
    public string? JobGradeId { get; set; }
    public string? LegalEmployerName { get; set; }
    public decimal? WorkingHoursPerWeek { get; set; }
    public int? NoticePeriodDays { get; set; }
    public decimal? BaseSalary { get; set; }
    public string Currency { get; set; } = string.Empty;
    public string? DocumentMediaId { get; set; }
    public string? DocumentFileName { get; set; }
    public string? Notes { get; set; }
    public string? PreviousContractId { get; set; }
    public string? AmendmentReason { get; set; }
    public bool IsActive { get; set; }
    public bool ExpiringSoon { get; set; }
    public bool IsExpired { get; set; }

    [AstraValueConverter(
        typeof(EmploymentContractMaps),
        nameof(EmploymentContractMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="EmploymentContract"/>.
/// </summary>
public static partial class EmploymentContractMaps
{
    [AstraGenerateMapping]
    public static partial EmploymentContractDto ToDto(this EmploymentContractModel model);

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static EmploymentContractModel ToModel(
        this EmploymentContract entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        var today = DateTime.UtcNow.Date;
        var expiringSoon =
            entity.IsActive
            && entity.EndDate.HasValue
            && entity.EndDate.Value >= today
            && entity.EndDate.Value <= today.AddDays(30);
        var isExpired = entity.EndDate.HasValue && entity.EndDate.Value < today;

        return new EmploymentContractModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = ids.Encrypt(entity.StaffMemberId),
            ContractNumber = entity.ContractNumber,
            ContractType = entity.ContractType.ToString(),
            Status = entity.Status.ToString(),
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            SignedDate = entity.SignedDate,
            JobTitle = entity.JobTitle,
            JobGradeId = entity.JobGradeId.HasValue ? ids.Encrypt(entity.JobGradeId.Value) : null,
            LegalEmployerName = entity.LegalEmployerName,
            WorkingHoursPerWeek = entity.WorkingHoursPerWeek,
            NoticePeriodDays = entity.NoticePeriodDays,
            BaseSalary = entity.BaseSalary,
            Currency = entity.Currency,
            DocumentMediaId = entity.DocumentMediaId.HasValue
                ? ids.Encrypt(entity.DocumentMediaId.Value)
                : null,
            DocumentFileName = entity.DocumentFileName,
            Notes = entity.Notes,
            PreviousContractId = entity.PreviousContractId.HasValue
                ? ids.Encrypt(entity.PreviousContractId.Value)
                : null,
            AmendmentReason = entity.AmendmentReason,
            IsActive = entity.IsActive,
            ExpiringSoon = expiringSoon,
            IsExpired = isExpired,
            CreatedAt = entity.CreatedAt,
        };
    }

    public static EmploymentContractResponse ToResponse(
        this EmploymentContract entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new EmploymentContractResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.ContractNumber,
            dto.ContractType,
            dto.Status,
            dto.StartDate,
            dto.EndDate,
            dto.SignedDate,
            dto.JobTitle,
            dto.JobGradeId,
            dto.LegalEmployerName,
            dto.WorkingHoursPerWeek,
            dto.NoticePeriodDays,
            dto.BaseSalary,
            dto.Currency,
            dto.DocumentMediaId,
            dto.DocumentFileName,
            dto.Notes,
            dto.PreviousContractId,
            dto.AmendmentReason,
            dto.IsActive,
            dto.ExpiringSoon,
            dto.IsExpired,
            dto.CreatedAt
        );
    }
}
