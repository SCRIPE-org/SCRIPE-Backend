using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="BookingHold"/> using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class BookingHoldMaps
{
    /// <summary>
    /// Maps a <see cref="BookingHoldModel"/> to a <see cref="BookingHoldProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial BookingHoldProjection ToProjection(this BookingHoldModel model);

    /// <summary>
    /// Maps a <see cref="BookingHoldModel"/> to a <see cref="BookingHoldListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial BookingHoldListProjection ToListProjection(this BookingHoldModel model);

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Identity converter for <see cref="BookingHoldStatus"/> properties.</summary>
    public static BookingHoldStatus IdentityStatus(BookingHoldStatus value) => value;

    /// <summary>
    /// Converts a domain <see cref="BookingHold"/> entity into a flat <see cref="BookingHoldModel"/>.
    /// </summary>
    public static BookingHoldModel ToModel(this BookingHold entity, SecureIdMapper? ids = null)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new BookingHoldModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            ReservationId =
                ids is not null
                    ? ids.Encrypt(entity.ReservationId)
                    : entity.ReservationId.ToString("D"),
            BookingRequestId = entity.BookingRequestId.HasValue
                ? (
                    ids is not null
                        ? ids.Encrypt(entity.BookingRequestId.Value)
                        : entity.BookingRequestId.Value.ToString("D")
                )
                : null,
            IdempotencyKey = entity.IdempotencyKey,
            Status = entity.Status,
            ExpiresAtUtc = entity.ExpiresAtUtc,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="BookingHold"/> entity to <see cref="BookingHoldResponse"/> via the compile-time <see cref="ToProjection"/> pipeline.
    /// </summary>
    public static BookingHoldResponse ToResponse(this BookingHold entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToProjection();

        return new BookingHoldResponse(
            dto.Id,
            dto.ReservationId,
            dto.BookingRequestId,
            dto.IdempotencyKey,
            dto.Status,
            dto.ExpiresAtUtc,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>
    /// Maps a domain <see cref="BookingHold"/> entity to <see cref="BookingHoldListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static BookingHoldListResponse ToListResponse(
        this BookingHold entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListProjection();

        return new BookingHoldListResponse(
            dto.Id,
            dto.ReservationId,
            dto.Status,
            dto.ExpiresAtUtc,
            dto.CreatedAt
        );
    }
}
