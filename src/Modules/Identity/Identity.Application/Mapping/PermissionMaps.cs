using AstraFlow.Mapper;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="Permission"/> detail and list projections using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class PermissionMaps
{
    /// <summary>
    /// Maps a <see cref="PermissionMapModel"/> to a <see cref="PermissionMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial PermissionMapDto ToDto(this PermissionMapModel model);

    /// <summary>
    /// Maps a <see cref="PermissionListMapModel"/> to a <see cref="PermissionListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial PermissionListMapDto ToListDto(this PermissionListMapModel model);

    /// <summary>
    /// Converts a domain <see cref="Permission"/> entity into a flat <see cref="PermissionMapModel"/>.
    /// </summary>
    public static PermissionMapModel ToModel(this Permission entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new PermissionMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Resource = entity.Resource,
            Action = entity.Action,
            Code = $"{entity.Resource}.{entity.Action}",
            DefaultScope = entity.DefaultScope,
            DescriptionEn = entity.DescriptionEn ?? string.Empty,
            DescriptionAr = entity.DescriptionAr ?? string.Empty,
            NameEn = entity.NameEn ?? string.Empty,
            NameAr = entity.NameAr ?? string.Empty,
            Category = entity.Category ?? string.Empty,
            DisplayOrder = entity.DisplayOrder,
            PlatformOnly = entity.PlatformOnly,
        };
    }

    /// <summary>
    /// Converts a domain <see cref="Permission"/> entity into a flat <see cref="PermissionListMapModel"/>.
    /// </summary>
    public static PermissionListMapModel ToListModel(this Permission entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new PermissionListMapModel
        {
            Id = ids.Encrypt(entity.Id),
            PermissionCode = $"{entity.Resource}.{entity.Action}",
            DescriptionEn = entity.DescriptionEn ?? string.Empty,
            DescriptionAr = entity.DescriptionAr ?? string.Empty,
            Category = entity.Category ?? string.Empty,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Permission"/> entity to <see cref="PermissionResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static PermissionResponse ToResponse(this Permission entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new PermissionResponse(
            dto.Id,
            dto.Resource,
            dto.Action,
            dto.Code,
            dto.DefaultScope,
            dto.DescriptionEn,
            dto.DescriptionAr,
            dto.NameEn,
            dto.NameAr,
            dto.Category,
            dto.DisplayOrder,
            dto.PlatformOnly
        );
    }

    /// <summary>
    /// Maps a domain <see cref="Permission"/> entity to <see cref="PermissionListResponse"/> via <see cref="ToListDto"/>.
    /// </summary>
    public static PermissionListResponse ToListResponse(this Permission entity, SecureIdMapper ids)
    {
        var dto = entity.ToListModel(ids).ToListDto();
        return new PermissionListResponse(
            dto.Id,
            dto.PermissionCode,
            dto.DescriptionEn,
            dto.DescriptionAr,
            dto.Category
        );
    }
}
