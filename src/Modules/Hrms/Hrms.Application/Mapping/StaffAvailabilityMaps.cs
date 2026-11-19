using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat StaffAvailability projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class StaffAvailabilityModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public int DayOfWeek { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="StaffAvailability"/> records.
/// </summary>
public sealed class StaffAvailabilityDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public int DayOfWeek { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }

    [AstraValueConverter(
        typeof(StaffAvailabilityMaps),
        nameof(StaffAvailabilityMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(StaffAvailabilityMaps),
        nameof(StaffAvailabilityMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="StaffAvailability"/> records.
/// </summary>
public sealed class StaffAvailabilityListDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public int DayOfWeek { get; set; }
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="StaffAvailability"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class StaffAvailabilityMaps
{
    /// <summary>Maps a <see cref="StaffAvailabilityModel"/> to a <see cref="StaffAvailabilityDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial StaffAvailabilityDto ToDto(this StaffAvailabilityModel model);

    /// <summary>Maps a <see cref="StaffAvailabilityModel"/> to a <see cref="StaffAvailabilityListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial StaffAvailabilityListDto ToListDto(this StaffAvailabilityModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="StaffAvailability"/> entity into a flat <see cref="StaffAvailabilityModel"/>.</summary>
    public static StaffAvailabilityModel ToModel(this StaffAvailability entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new StaffAvailabilityModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = entity.StaffMemberId,
            DayOfWeek = entity.DayOfWeek,
            StartTime = entity.StartTime,
            EndTime = entity.EndTime,
            IsAvailable = entity.IsAvailable,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="StaffAvailability"/> entity to <see cref="StaffAvailabilityResponse"/> via <see cref="ToDto"/>.</summary>
    public static StaffAvailabilityResponse ToResponse(
        this StaffAvailability entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new StaffAvailabilityResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.DayOfWeek,
            dto.StartTime,
            dto.EndTime,
            dto.IsAvailable,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="StaffAvailability"/> entity to <see cref="StaffAvailabilityListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static StaffAvailabilityListResponse ToListResponse(
        this StaffAvailability entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new StaffAvailabilityListResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.DayOfWeek,
            dto.StartTime,
            dto.EndTime,
            dto.IsAvailable
        );
    }
}
