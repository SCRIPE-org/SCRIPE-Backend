using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="BookingRequest"/> using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class BookingRequestMaps
{
    /// <summary>
    /// Maps a <see cref="BookingRequestModel"/> to a <see cref="BookingRequestProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial BookingRequestProjection ToProjection(this BookingRequestModel model);

    /// <summary>
    /// Maps a <see cref="BookingRequestModel"/> to a <see cref="BookingRequestListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial BookingRequestListProjection ToListProjection(
        this BookingRequestModel model
    );

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="BookingRequest"/> entity into a flat <see cref="BookingRequestModel"/>.
    /// </summary>
    public static BookingRequestModel ToModel(
        this BookingRequest entity,
        SecureIdMapper? ids = null
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new BookingRequestModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            ReservationId =
                ids is not null
                    ? ids.Encrypt(entity.ReservationId)
                    : entity.ReservationId.ToString("D"),
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="BookingRequest"/> entity to <see cref="BookingRequestResponse"/> via the compile-time <see cref="ToProjection"/> pipeline.
    /// </summary>
    public static BookingRequestResponse ToResponse(
        this BookingRequest entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToProjection();

        return new BookingRequestResponse(
            dto.Id,
            dto.ReservationId,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>
    /// Maps a domain <see cref="BookingRequest"/> entity to <see cref="BookingRequestListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static BookingRequestListResponse ToListResponse(
        this BookingRequest entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListProjection();

        return new BookingRequestListResponse(dto.Id, dto.ReservationId, dto.CreatedAt);
    }
}
