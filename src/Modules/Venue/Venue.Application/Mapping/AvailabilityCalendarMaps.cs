using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="AvailabilityCalendar"/> using AstraFlow 2.3.0 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class AvailabilityCalendarMaps
{
    /// <summary>
    /// Maps an <see cref="AvailabilityCalendarModel"/> to an <see cref="AvailabilityCalendarProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AvailabilityCalendarProjection ToProjection(
        this AvailabilityCalendarModel model
    );

    /// <summary>
    /// Maps an <see cref="AvailabilityCalendarModel"/> to an <see cref="AvailabilityCalendarListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AvailabilityCalendarListProjection ToListProjection(
        this AvailabilityCalendarModel model
    );

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Identity converter for <see cref="AvailabilityCalendarStatus"/> properties.</summary>
    public static AvailabilityCalendarStatus IdentityStatus(AvailabilityCalendarStatus value) =>
        value;

    /// <summary>Identity converter for ordered <see cref="AvailabilityWindowResponse"/> collections.</summary>
    public static IReadOnlyList<AvailabilityWindowResponse> IdentityWindows(
        IReadOnlyList<AvailabilityWindowResponse> value
    ) => value;

    /// <summary>
    /// Converts a domain <see cref="AvailabilityCalendar"/> entity into a flat <see cref="AvailabilityCalendarModel"/>.
    /// </summary>
    public static AvailabilityCalendarModel ToModel(
        this AvailabilityCalendar entity,
        SecureIdMapper? ids = null,
        bool includeWindows = true
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        IReadOnlyList<AvailabilityWindowResponse> windows = [];
        if (includeWindows)
        {
            windows = entity
                .Windows.OrderBy(w => w.DayOfWeek)
                .ThenBy(w => w.StartLocal)
                .Select(w => new AvailabilityWindowResponse(
                    ids is not null ? ids.Encrypt(w.Id) : w.Id.ToString("D"),
                    w.DayOfWeek,
                    w.StartLocal,
                    w.EndLocal,
                    w.CapacityOverride
                ))
                .ToList();
        }

        return new AvailabilityCalendarModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            ResourceId =
                ids is not null ? ids.Encrypt(entity.ResourceId) : entity.ResourceId.ToString("D"),
            TimeZoneId = entity.TimeZoneId,
            EffectiveFrom = entity.EffectiveFrom,
            EffectiveTo = entity.EffectiveTo,
            Status = entity.Status,
            Windows = windows,
            Version = entity.Version,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            RowVersionBase64 =
                entity.RowVersion is { Length: > 0 }
                    ? Convert.ToBase64String(entity.RowVersion)
                    : null,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="AvailabilityCalendar"/> entity to <see cref="AvailabilityCalendarResponse"/> via the compile-time <see cref="ToProjection"/> pipeline.
    /// </summary>
    public static AvailabilityCalendarResponse ToResponse(
        this AvailabilityCalendar entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids, includeWindows: true).ToProjection();
        byte[]? rowVersion = string.IsNullOrEmpty(dto.RowVersionBase64)
            ? null
            : Convert.FromBase64String(dto.RowVersionBase64);

        return new AvailabilityCalendarResponse(
            dto.Id,
            dto.ResourceId,
            dto.TimeZoneId,
            dto.EffectiveFrom,
            dto.EffectiveTo,
            dto.Status,
            dto.Windows,
            dto.Version,
            dto.CreatedAt,
            dto.ModifiedAt,
            rowVersion
        );
    }

    /// <summary>
    /// Maps a domain <see cref="AvailabilityCalendar"/> entity to <see cref="AvailabilityCalendarListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static AvailabilityCalendarListResponse ToListResponse(
        this AvailabilityCalendar entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids, includeWindows: false).ToListProjection();

        return new AvailabilityCalendarListResponse(
            dto.Id,
            dto.ResourceId,
            dto.TimeZoneId,
            dto.EffectiveFrom,
            dto.EffectiveTo,
            dto.Status,
            dto.CreatedAt
        );
    }
}
