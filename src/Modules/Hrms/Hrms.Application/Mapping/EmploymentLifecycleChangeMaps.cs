using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat EmploymentLifecycleChange projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class EmploymentLifecycleChangeModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string ChangeType { get; set; } = string.Empty;
    public DateTime EffectiveDate { get; set; }
    public string? Reason { get; set; }
    public string? Notes { get; set; }
    public string? PreviousSummary { get; set; }
    public string? NewSummary { get; set; }
    public string? PreviousHomeBranchId { get; set; }
    public string? NewHomeBranchId { get; set; }
    public string? PreviousPrimaryDepartmentId { get; set; }
    public string? NewPrimaryDepartmentId { get; set; }
    public string? PreviousJobDefinitionId { get; set; }
    public string? NewJobDefinitionId { get; set; }
    public string? PreviousJobGradeId { get; set; }
    public string? NewJobGradeId { get; set; }
    public string? PreviousDirectManagerId { get; set; }
    public string? NewDirectManagerId { get; set; }
    public DateTime? PreviousEndDate { get; set; }
    public DateTime? NewEndDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="EmploymentLifecycleChange"/>.
/// </summary>
public sealed class EmploymentLifecycleChangeDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string ChangeType { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(EmploymentLifecycleChangeMaps),
        nameof(EmploymentLifecycleChangeMaps.IdentityDateTime)
    )]
    public DateTime EffectiveDate { get; set; }

    public string? Reason { get; set; }
    public string? Notes { get; set; }
    public string? PreviousSummary { get; set; }
    public string? NewSummary { get; set; }
    public string? PreviousHomeBranchId { get; set; }
    public string? NewHomeBranchId { get; set; }
    public string? PreviousPrimaryDepartmentId { get; set; }
    public string? NewPrimaryDepartmentId { get; set; }
    public string? PreviousJobDefinitionId { get; set; }
    public string? NewJobDefinitionId { get; set; }
    public string? PreviousJobGradeId { get; set; }
    public string? NewJobGradeId { get; set; }
    public string? PreviousDirectManagerId { get; set; }
    public string? NewDirectManagerId { get; set; }

    [AstraValueConverter(
        typeof(EmploymentLifecycleChangeMaps),
        nameof(EmploymentLifecycleChangeMaps.IdentityNullableDateTime)
    )]
    public DateTime? PreviousEndDate { get; set; }

    [AstraValueConverter(
        typeof(EmploymentLifecycleChangeMaps),
        nameof(EmploymentLifecycleChangeMaps.IdentityNullableDateTime)
    )]
    public DateTime? NewEndDate { get; set; }

    [AstraValueConverter(
        typeof(EmploymentLifecycleChangeMaps),
        nameof(EmploymentLifecycleChangeMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    public string? CreatedBy { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="EmploymentLifecycleChange"/>.
/// </summary>
public static partial class EmploymentLifecycleChangeMaps
{
    [AstraGenerateMapping]
    public static partial EmploymentLifecycleChangeDto ToDto(
        this EmploymentLifecycleChangeModel model
    );

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static EmploymentLifecycleChangeModel ToModel(
        this EmploymentLifecycleChange entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new EmploymentLifecycleChangeModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = ids.Encrypt(entity.StaffMemberId),
            ChangeType = entity.ChangeType,
            EffectiveDate = entity.EffectiveDate,
            Reason = entity.Reason,
            Notes = entity.Notes,
            PreviousSummary = entity.PreviousSummary,
            NewSummary = entity.NewSummary,
            PreviousHomeBranchId = entity.PreviousHomeBranchId.HasValue
                ? ids.Encrypt(entity.PreviousHomeBranchId.Value)
                : null,
            NewHomeBranchId = entity.NewHomeBranchId.HasValue
                ? ids.Encrypt(entity.NewHomeBranchId.Value)
                : null,
            PreviousPrimaryDepartmentId = entity.PreviousPrimaryDepartmentId.HasValue
                ? ids.Encrypt(entity.PreviousPrimaryDepartmentId.Value)
                : null,
            NewPrimaryDepartmentId = entity.NewPrimaryDepartmentId.HasValue
                ? ids.Encrypt(entity.NewPrimaryDepartmentId.Value)
                : null,
            PreviousJobDefinitionId = entity.PreviousJobDefinitionId.HasValue
                ? ids.Encrypt(entity.PreviousJobDefinitionId.Value)
                : null,
            NewJobDefinitionId = entity.NewJobDefinitionId.HasValue
                ? ids.Encrypt(entity.NewJobDefinitionId.Value)
                : null,
            PreviousJobGradeId = entity.PreviousJobGradeId.HasValue
                ? ids.Encrypt(entity.PreviousJobGradeId.Value)
                : null,
            NewJobGradeId = entity.NewJobGradeId.HasValue
                ? ids.Encrypt(entity.NewJobGradeId.Value)
                : null,
            PreviousDirectManagerId = entity.PreviousDirectManagerId.HasValue
                ? ids.Encrypt(entity.PreviousDirectManagerId.Value)
                : null,
            NewDirectManagerId = entity.NewDirectManagerId.HasValue
                ? ids.Encrypt(entity.NewDirectManagerId.Value)
                : null,
            PreviousEndDate = entity.PreviousEndDate,
            NewEndDate = entity.NewEndDate,
            CreatedAt = entity.CreatedAt,
            CreatedBy = entity.CreatedBy.HasValue ? ids.Encrypt(entity.CreatedBy.Value) : null,
        };
    }

    public static EmploymentLifecycleChangeResponse ToResponse(
        this EmploymentLifecycleChange entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new EmploymentLifecycleChangeResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.ChangeType,
            dto.EffectiveDate,
            dto.Reason,
            dto.Notes,
            dto.PreviousSummary,
            dto.NewSummary,
            dto.PreviousHomeBranchId,
            dto.NewHomeBranchId,
            dto.PreviousPrimaryDepartmentId,
            dto.NewPrimaryDepartmentId,
            dto.PreviousJobDefinitionId,
            dto.NewJobDefinitionId,
            dto.PreviousJobGradeId,
            dto.NewJobGradeId,
            dto.PreviousDirectManagerId,
            dto.NewDirectManagerId,
            dto.PreviousEndDate,
            dto.NewEndDate,
            dto.CreatedAt,
            dto.CreatedBy
        );
    }
}
