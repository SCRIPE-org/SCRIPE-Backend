using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat LeaveType projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class LeaveTypeModel
{
    public string Id { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public LeaveCategory Category { get; set; }
    public bool DeductsFromAnnualBalance { get; set; }
    public int? MaxConsecutiveDays { get; set; }
    public int? MaxDaysPerYear { get; set; }
    public bool RequiresAttachment { get; set; }
    public bool IsPaid { get; set; }
    public bool IsActive { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="LeaveType"/>.
/// </summary>
public sealed class LeaveTypeDto
{
    public string Id { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;

    [AstraValueConverter(typeof(LeaveTypeMaps), nameof(LeaveTypeMaps.IdentityLeaveCategory))]
    public LeaveCategory Category { get; set; }

    public bool DeductsFromAnnualBalance { get; set; }
    public int? MaxConsecutiveDays { get; set; }
    public int? MaxDaysPerYear { get; set; }
    public bool RequiresAttachment { get; set; }
    public bool IsPaid { get; set; }
    public bool IsActive { get; set; }
    public string? Description { get; set; }

    [AstraValueConverter(typeof(LeaveTypeMaps), nameof(LeaveTypeMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="LeaveType"/>.
/// </summary>
public sealed class LeaveTypeListDto
{
    public string Id { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;

    [AstraValueConverter(typeof(LeaveTypeMaps), nameof(LeaveTypeMaps.IdentityLeaveCategory))]
    public LeaveCategory Category { get; set; }

    public bool DeductsFromAnnualBalance { get; set; }
    public bool RequiresAttachment { get; set; }
    public bool IsPaid { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="LeaveType"/>.
/// </summary>
public static partial class LeaveTypeMaps
{
    [AstraGenerateMapping]
    public static partial LeaveTypeDto ToDto(this LeaveTypeModel model);

    [AstraGenerateMapping]
    public static partial LeaveTypeListDto ToListDto(this LeaveTypeModel model);

    public static LeaveCategory IdentityLeaveCategory(LeaveCategory value) => value;

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static LeaveTypeModel ToModel(this LeaveType entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new LeaveTypeModel
        {
            Id = ids.Encrypt(entity.Id),
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            Code = entity.Code,
            Category = entity.Category,
            DeductsFromAnnualBalance = entity.DeductsFromAnnualBalance,
            MaxConsecutiveDays = entity.MaxConsecutiveDays,
            MaxDaysPerYear = entity.MaxDaysPerYear,
            RequiresAttachment = entity.RequiresAttachment,
            IsPaid = entity.IsPaid,
            IsActive = entity.IsActive,
            Description = entity.Description,
            CreatedAt = entity.CreatedAt,
        };
    }

    public static LeaveTypeResponse ToResponse(this LeaveType entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new LeaveTypeResponse(
            dto.Id,
            dto.NameEn,
            dto.NameAr,
            dto.Code,
            dto.Category,
            dto.DeductsFromAnnualBalance,
            dto.MaxConsecutiveDays,
            dto.MaxDaysPerYear,
            dto.RequiresAttachment,
            dto.IsPaid,
            dto.IsActive,
            dto.Description,
            dto.CreatedAt
        );
    }

    public static LeaveTypeListResponse ToListResponse(this LeaveType entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new LeaveTypeListResponse(
            dto.Id,
            dto.NameEn,
            dto.NameAr,
            dto.Code,
            dto.Category,
            dto.DeductsFromAnnualBalance,
            dto.RequiresAttachment,
            dto.IsPaid,
            dto.IsActive
        );
    }
}
