using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat WorkSchedule projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class WorkScheduleModel
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public decimal WeeklyHours { get; set; }
    public int GraceLateMinutes { get; set; }
    public int GraceEarlyDepartureMinutes { get; set; }
    public int WorkingDaysCount { get; set; }
    public List<WorkScheduleDayDto> Days { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="WorkSchedule"/>.
/// </summary>
public sealed class WorkScheduleDto
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public decimal WeeklyHours { get; set; }
    public int GraceLateMinutes { get; set; }
    public int GraceEarlyDepartureMinutes { get; set; }
    public int WorkingDaysCount { get; set; }

    [AstraValueConverter(typeof(WorkScheduleMaps), nameof(WorkScheduleMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(WorkScheduleMaps),
        nameof(WorkScheduleMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="WorkSchedule"/>.
/// </summary>
public static partial class WorkScheduleMaps
{
    [AstraGenerateMapping]
    public static partial WorkScheduleDto ToDto(this WorkScheduleModel model);

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static WorkScheduleModel ToModel(this WorkSchedule entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        var days =
            entity.Days != null
                ? entity
                    .Days.OrderBy(d => (int)d.DayOfWeek)
                    .Select(d => new WorkScheduleDayDto(
                        (int)d.DayOfWeek,
                        d.IsWorkingDay,
                        d.StartTime?.ToString(@"hh\:mm"),
                        d.EndTime?.ToString(@"hh\:mm"),
                        d.BreakMinutes,
                        d.ExpectedHours
                    ))
                    .ToList()
                : new List<WorkScheduleDayDto>();

        return new WorkScheduleModel
        {
            Id = ids.Encrypt(entity.Id),
            Code = entity.Code,
            Name = entity.Name,
            Description = entity.Description,
            IsActive = entity.IsActive,
            WeeklyHours = entity.WeeklyHours,
            GraceLateMinutes = entity.GraceLateMinutes,
            GraceEarlyDepartureMinutes = entity.GraceEarlyDepartureMinutes,
            WorkingDaysCount = entity.Days?.Count(d => d.IsWorkingDay) ?? 0,
            Days = days,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    public static WorkScheduleResponse ToResponse(this WorkSchedule entity, SecureIdMapper ids)
    {
        var model = entity.ToModel(ids);
        var dto = model.ToDto();
        return new WorkScheduleResponse(
            dto.Id,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.IsActive,
            dto.WeeklyHours,
            dto.GraceLateMinutes,
            dto.GraceEarlyDepartureMinutes,
            model.Days,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    public static WorkScheduleListResponse ToListResponse(
        this WorkSchedule entity,
        SecureIdMapper ids
    )
    {
        var model = entity.ToModel(ids);
        var dto = model.ToDto();
        return new WorkScheduleListResponse(
            dto.Id,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.IsActive,
            dto.WeeklyHours,
            dto.WorkingDaysCount,
            dto.CreatedAt,
            dto.GraceLateMinutes,
            dto.GraceEarlyDepartureMinutes,
            model.Days
        );
    }
}
