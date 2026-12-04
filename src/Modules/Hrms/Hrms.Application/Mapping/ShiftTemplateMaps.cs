using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat ShiftTemplate projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class ShiftTemplateModel
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public bool IsOvernight { get; set; }
    public int BreakMinutes { get; set; }
    public decimal DurationHours { get; set; }
    public int GraceLateMinutes { get; set; }
    public int GraceEarlyDepartureMinutes { get; set; }
    public bool IsActive { get; set; }
    public string FormattedTimeRange { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="ShiftTemplate"/>.
/// </summary>
public sealed class ShiftTemplateDto
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public bool IsOvernight { get; set; }
    public int BreakMinutes { get; set; }
    public decimal DurationHours { get; set; }
    public int GraceLateMinutes { get; set; }
    public int GraceEarlyDepartureMinutes { get; set; }
    public bool IsActive { get; set; }
    public string FormattedTimeRange { get; set; } = string.Empty;

    [AstraValueConverter(typeof(ShiftTemplateMaps), nameof(ShiftTemplateMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(ShiftTemplateMaps),
        nameof(ShiftTemplateMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="ShiftTemplate"/>.
/// </summary>
public static partial class ShiftTemplateMaps
{
    [AstraGenerateMapping]
    public static partial ShiftTemplateDto ToDto(this ShiftTemplateModel model);

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static ShiftTemplateModel ToModel(this ShiftTemplate entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        var startFormatted = entity.StartTime.ToString(@"hh\:mm");
        var endFormatted = entity.EndTime.ToString(@"hh\:mm");
        var formattedTime = entity.IsOvernight
            ? $"{startFormatted} - {endFormatted} (+1)"
            : $"{startFormatted} - {endFormatted}";

        return new ShiftTemplateModel
        {
            Id = ids.Encrypt(entity.Id),
            Code = entity.Code,
            Name = entity.Name,
            Description = entity.Description,
            StartTime = startFormatted,
            EndTime = endFormatted,
            IsOvernight = entity.IsOvernight,
            BreakMinutes = entity.BreakMinutes,
            DurationHours = entity.DurationHours,
            GraceLateMinutes = entity.GraceLateMinutes,
            GraceEarlyDepartureMinutes = entity.GraceEarlyDepartureMinutes,
            IsActive = entity.IsActive,
            FormattedTimeRange = formattedTime,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    public static ShiftTemplateResponse ToResponse(this ShiftTemplate entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new ShiftTemplateResponse(
            dto.Id,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.StartTime,
            dto.EndTime,
            dto.IsOvernight,
            dto.BreakMinutes,
            dto.DurationHours,
            dto.GraceLateMinutes,
            dto.GraceEarlyDepartureMinutes,
            dto.IsActive,
            dto.FormattedTimeRange,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    public static ShiftTemplateListResponse ToListResponse(
        this ShiftTemplate entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new ShiftTemplateListResponse(
            dto.Id,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.StartTime,
            dto.EndTime,
            dto.IsOvernight,
            dto.BreakMinutes,
            dto.DurationHours,
            dto.GraceLateMinutes,
            dto.GraceEarlyDepartureMinutes,
            dto.IsActive,
            dto.FormattedTimeRange,
            dto.CreatedAt
        );
    }
}
