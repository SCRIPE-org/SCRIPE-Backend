using AstraFlow.Mapper;
using Venue.Application.DTOs;
using Venue.Domain.Entities;

namespace Venue.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="VenueProfile"/> using AstraFlow 2.3.0 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class VenueProfileMaps
{
    /// <summary>
    /// Maps a <see cref="VenueProfileModel"/> to a <see cref="VenueProfileProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial VenueProfileProjection ToProjection(this VenueProfileModel model);

    /// <summary>
    /// Maps a <see cref="VenueProfileModel"/> to a <see cref="VenueProfileListProjection"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial VenueProfileListProjection ToListProjection(
        this VenueProfileModel model
    );

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="VenueProfile"/> entity into a flat <see cref="VenueProfileModel"/>.
    /// </summary>
    public static VenueProfileModel ToModel(
        this VenueProfile entity,
        SecureIdMapper? ids = null
    )
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new VenueProfileModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            SiteId = ids is not null ? ids.Encrypt(entity.SiteId) : entity.SiteId.ToString("D"),
            Code = entity.Code,
            Name = entity.Name,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            SiteName = null,
            EnableGuestExperience = entity.EnableGuestExperience,
            ExposeCancellationToGuests = entity.ExposeCancellationToGuests,
            RowVersionBase64 =
                entity.RowVersion is not null ? Convert.ToBase64String(entity.RowVersion) : null,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="VenueProfile"/> entity to <see cref="VenueProfileResponse"/> via the compile-time <see cref="ToProjection"/> pipeline.
    /// </summary>
    public static VenueProfileResponse ToResponse(this VenueProfile entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToProjection();

        return new VenueProfileResponse(
            dto.Id,
            dto.SiteId,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.SiteName,
            dto.EnableGuestExperience,
            dto.ExposeCancellationToGuests,
            dto.RowVersionBase64 is not null ? Convert.FromBase64String(dto.RowVersionBase64) : null
        );
    }

    /// <summary>
    /// Maps a domain <see cref="VenueProfile"/> entity to <see cref="VenueProfileListResponse"/> via the compile-time <see cref="ToListProjection"/> pipeline.
    /// </summary>
    public static VenueProfileListResponse ToListResponse(
        this VenueProfile entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListProjection();

        return new VenueProfileListResponse(
            dto.Id,
            dto.SiteId,
            dto.Code,
            dto.Name,
            dto.Description,
            dto.IsActive,
            dto.CreatedAt,
            dto.SiteName,
            dto.EnableGuestExperience,
            dto.ExposeCancellationToGuests,
            dto.RowVersionBase64 is not null ? Convert.FromBase64String(dto.RowVersionBase64) : null
        );
    }
}
