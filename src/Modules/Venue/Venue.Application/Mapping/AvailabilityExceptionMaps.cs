using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="AvailabilityException"/> using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class AvailabilityExceptionMaps
{
    /// <summary>
    /// Maps an <see cref="AvailabilityExceptionModel"/> to an <see cref="AvailabilityExceptionProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AvailabilityExceptionProjection ToProjection(
        this AvailabilityExceptionModel model
    );

    /// <summary>
    /// Maps an <see cref="AvailabilityExceptionModel"/> to an <see cref="AvailabilityExceptionListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial AvailabilityExceptionListProjection ToListProjection(
        this AvailabilityExceptionModel model
    );

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Identity converter for <see cref="AvailabilityExceptionMode"/> properties.</summary>
    public static AvailabilityExceptionMode IdentityMode(AvailabilityExceptionMode value) => value;

    /// <summary>Identity converter for <see cref="AvailabilityExceptionSource"/> properties.</summary>
    public static AvailabilityExceptionSource IdentitySource(AvailabilityExceptionSource value) =>
        value;

    /// <summary>
    /// Converts a domain <see cref="AvailabilityException"/> entity into a flat <see cref="AvailabilityExceptionModel"/>.
    /// </summary>
    public static AvailabilityExceptionModel ToModel(
        this AvailabilityException entity,
        SecureIdMapper? ids = null
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new AvailabilityExceptionModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            ResourceId = ids is not null
                ? ids.Encrypt(entity.ResourceId)
                : entity.ResourceId.ToString("D"),
            StartUtc = entity.StartUtc,
            EndUtc = entity.EndUtc,
            TimeZoneId = entity.TimeZoneId,
            Mode = entity.Mode,
            Reason = entity.Reason,
            Priority = entity.Priority,
            Source = entity.Source,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="AvailabilityException"/> entity to <see cref="AvailabilityExceptionResponse"/> via the compile-time <see cref="ToProjection"/> pipeline.
    /// </summary>
    public static AvailabilityExceptionResponse ToResponse(
        this AvailabilityException entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToProjection();

        return new AvailabilityExceptionResponse(
            dto.Id,
            dto.ResourceId,
            dto.StartUtc,
            dto.EndUtc,
            dto.TimeZoneId,
            dto.Mode,
            dto.Reason,
            dto.Priority,
            dto.Source,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>
    /// Maps a domain <see cref="AvailabilityException"/> entity to <see cref="AvailabilityExceptionListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static AvailabilityExceptionListResponse ToListResponse(
        this AvailabilityException entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListProjection();

        return new AvailabilityExceptionListResponse(
            dto.Id,
            dto.ResourceId,
            dto.StartUtc,
            dto.EndUtc,
            dto.Mode,
            dto.Priority,
            dto.CreatedAt
        );
    }
}
