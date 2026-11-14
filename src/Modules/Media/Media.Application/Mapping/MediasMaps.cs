using AstraFlow.Mapper;
using Media.Application.DTOs;
using Media.Domain.Entities;

namespace Media.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="Medias"/> using AstraFlow 2.3.0 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class MediasMaps
{
    /// <summary>
    /// Maps a <see cref="MediasModel"/> to a <see cref="MediasDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial MediasDto ToDto(this MediasModel model);

    /// <summary>
    /// Maps a <see cref="MediasModel"/> to a <see cref="MediasListDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial MediasListDto ToListDto(this MediasModel model);

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="Medias"/> entity into a flat <see cref="MediasModel"/>.
    /// </summary>
    public static MediasModel ToModel(this Medias entity, SecureIdMapper? ids = null)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new MediasModel
        {
            Id = ids is not null ? ids.Encrypt(entity.Id) : entity.Id.ToString("D"),
            Name = entity.Name,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Medias"/> entity to <see cref="MediasDto"/> via <see cref="ToModel"/> and <see cref="ToDto"/>.
    /// </summary>
    public static MediasDto ToMediasDto(this Medias entity, SecureIdMapper? ids = null) =>
        entity.ToModel(ids).ToDto();

    /// <summary>
    /// Maps a domain <see cref="Medias"/> entity to <see cref="MediasResponse"/> via the compile-time <see cref="ToDto"/> pipeline.
    /// </summary>
    public static MediasResponse ToResponse(this Medias entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToMediasDto(ids);

        return new MediasResponse(
            dto.Id,
            dto.Name,
            dto.Description,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>
    /// Maps a domain <see cref="Medias"/> entity to <see cref="MediasListResponse"/> via the compile-time <see cref="ToListDto"/> pipeline.
    /// </summary>
    public static MediasListResponse ToListResponse(this Medias entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListDto();

        return new MediasListResponse(
            dto.Id,
            dto.Name,
            dto.Description,
            dto.IsActive,
            dto.CreatedAt
        );
    }
}
