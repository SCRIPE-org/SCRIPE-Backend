using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Source-generated compile-time mapper for Venue Facility models using AstraFlow 2.4.7 Roslyn generator.
/// Bridges domain entities via flat map models to support compile-time collection projections and SecureId encoding.
/// </summary>
public static partial class FacilityMaps
{
    /// <summary>
    /// Maps a flat <see cref="FacilityShowcaseMapModel"/> bridge to a <see cref="FacilityDto"/> at compile time.
    /// </summary>
    /// <param name="model">The flat facility showcase bridge model.</param>
    /// <returns>A mapped <see cref="FacilityDto"/> instance.</returns>
    [AstraGenerateMapping]
    public static partial FacilityDto ToDto(this FacilityShowcaseMapModel model);

    /// <summary>
    /// Projects a <see cref="FacilityModel"/> domain entity onto a flat <see cref="FacilityShowcaseMapModel"/>.
    /// </summary>
    /// <param name="facility">The source facility showcase domain entity.</param>
    /// <returns>A flat <see cref="FacilityShowcaseMapModel"/> ready for compile-time mapping.</returns>
    public static FacilityShowcaseMapModel ToMapModel(this FacilityModel facility)
    {
        ArgumentNullException.ThrowIfNull(facility);
        return new FacilityShowcaseMapModel
        {
            Id = facility.Id,
            Code = facility.Code,
            Name = facility.Name,
            Description = facility.Description,
            Amenities = [.. facility.Amenities],
            Courts = facility.Courts.Select(CourtMaps.ToMapModel).ToList()
        };
    }

    /// <summary>
    /// Maps a <see cref="FacilityModel"/> domain entity to a <see cref="FacilityDto"/>.
    /// Supports extension method invocation: <c>facility.ToDto()</c>.
    /// </summary>
    /// <param name="facility">The source facility showcase domain entity.</param>
    /// <returns>A mapped <see cref="FacilityDto"/> instance.</returns>
    public static FacilityDto ToDto(this FacilityModel facility) => facility.ToMapModel().ToDto();

    /// <summary>
    /// Maps a <see cref="FacilityResponseModel"/> to a <see cref="FacilityResponseProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial FacilityResponseProjection ToResponseProjection(
        this FacilityResponseModel model
    );

    /// <summary>
    /// Maps a <see cref="FacilityResponseModel"/> to a <see cref="FacilityListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial FacilityListProjection ToListProjection(
        this FacilityResponseModel model
    );

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="Facility"/> entity into a flat <see cref="FacilityResponseModel"/>.
    /// </summary>
    public static FacilityResponseModel ToResponseModel(
        this Facility entity,
        SecureIdMapper? ids = null
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new FacilityResponseModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            VenueProfileId =
                ids is not null
                    ? ids.Encrypt(entity.VenueProfileId)
                    : entity.VenueProfileId.ToString("D"),
            Code = entity.Code,
            Name = entity.Name,
            Description = entity.Description,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            VenueProfileName = entity.VenueProfile?.Name,
            RowVersionBase64 =
                entity.RowVersion is not null ? Convert.ToBase64String(entity.RowVersion) : null,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Facility"/> entity to <see cref="FacilityResponse"/> via the compile-time <see cref="ToResponseProjection"/> pipeline.
    /// </summary>
    public static FacilityResponse ToResponse(this Facility entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToResponseModel(ids).ToResponseProjection();

        return new FacilityResponse(
            dto.Id,
            dto.VenueProfileId,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.VenueProfileName,
            dto.RowVersionBase64 is not null ? Convert.FromBase64String(dto.RowVersionBase64) : null
        );
    }

    /// <summary>
    /// Maps a domain <see cref="Facility"/> entity to <see cref="FacilityListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static FacilityListResponse ToListResponse(this Facility entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToResponseModel(ids).ToListProjection();

        return new FacilityListResponse(
            dto.Id,
            dto.VenueProfileId,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.CreatedAt,
            dto.VenueProfileName
        );
    }
}
