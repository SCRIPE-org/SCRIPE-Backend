using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="Reservation"/> using AstraFlow 2.4.7 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class ReservationMaps
{
    /// <summary>
    /// Maps a <see cref="ReservationModel"/> to a <see cref="ReservationProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial ReservationProjection ToProjection(this ReservationModel model);

    /// <summary>
    /// Maps a <see cref="ReservationModel"/> to a <see cref="ReservationListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial ReservationListProjection ToListProjection(this ReservationModel model);

    /// <summary>Identity converter for <see cref="ReservationStatus"/> properties.</summary>
    public static ReservationStatus IdentityStatus(ReservationStatus value) => value;

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="Reservation"/> entity into a flat <see cref="ReservationModel"/>.
    /// </summary>
    public static ReservationModel ToModel(this Reservation entity, SecureIdMapper? ids = null)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new ReservationModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            ReservationNumber = entity.ReservationNumber,
            Status = entity.Status,
            ResourceId = ids is not null
                ? ids.Encrypt(entity.ResourceId)
                : entity.ResourceId.ToString("D"),
            RequestedStartUtc = entity.RequestedStartUtc,
            RequestedEndUtc = entity.RequestedEndUtc,
            Quantity = entity.Quantity,
            CustomerContactId = ids is not null
                ? ids.Encrypt(entity.CustomerContactId)
                : entity.CustomerContactId.ToString("D"),
            BookerContactId = ids is not null
                ? ids.Encrypt(entity.BookerContactId)
                : entity.BookerContactId.ToString("D"),
            PayerContactId = ids is not null
                ? ids.Encrypt(entity.PayerContactId)
                : entity.PayerContactId.ToString("D"),
            PriceSnapshotId = entity.PriceSnapshotId.HasValue
                ? (
                    ids is not null
                        ? ids.Encrypt(entity.PriceSnapshotId.Value)
                        : entity.PriceSnapshotId.Value.ToString("D")
                )
                : null,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Reservation"/> entity to <see cref="ReservationResponse"/> via the compile-time <see cref="ToProjection"/> pipeline.
    /// </summary>
    public static ReservationResponse ToResponse(this Reservation entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToProjection();

        return new ReservationResponse(
            dto.Id,
            dto.ReservationNumber,
            dto.Status,
            dto.ResourceId,
            dto.RequestedStartUtc,
            dto.RequestedEndUtc,
            dto.Quantity,
            dto.CustomerContactId,
            dto.BookerContactId,
            dto.PayerContactId,
            dto.PriceSnapshotId,
            dto.CreatedAt,
            dto.ModifiedAt,
            entity.SettlementMode,
            entity.ExternalSettlementStatus,
            entity.ExternalSettlementReference,
            entity.ExternalSettlementConfirmedAtUtc
        );
    }

    /// <summary>
    /// Maps a domain <see cref="Reservation"/> entity to <see cref="ReservationListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static ReservationListResponse ToListResponse(
        this Reservation entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListProjection();

        return new ReservationListResponse(
            dto.Id,
            dto.ReservationNumber,
            dto.Status,
            dto.ResourceId,
            dto.RequestedStartUtc,
            dto.RequestedEndUtc,
            dto.Quantity,
            dto.CreatedAt,
            entity.SettlementMode,
            entity.ExternalSettlementStatus,
            entity.ExternalSettlementReference,
            entity.ExternalSettlementConfirmedAtUtc
        );
    }
}
