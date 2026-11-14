using AstraFlow.Mapper;
using Integrations.Application.DTOs;
using Integrations.Domain.Entities;

namespace Integrations.Application.Mapping;

/// <summary>
/// Compile-time source-generated mapper for <see cref="Integration"/> using AstraFlow 2.3.0 Roslyn generator.
/// Emits zero-reflection direct property assignments at compile time.
/// </summary>
public static partial class IntegrationMaps
{
    /// <summary>
    /// Maps an <see cref="IntegrationModel"/> to an <see cref="IntegrationDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial IntegrationDto ToDto(this IntegrationModel model);

    /// <summary>
    /// Maps an <see cref="IntegrationModel"/> to an <see cref="IntegrationListDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial IntegrationListDto ToListDto(this IntegrationModel model);

    /// <summary>Identity converter for <see cref="DateTime"/> properties.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/> properties.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Converts a domain <see cref="Integration"/> entity into a flat <see cref="IntegrationModel"/>.
    /// </summary>
    public static IntegrationModel ToModel(this Integration entity, SecureIdMapper? ids = null)
    {
        ArgumentNullException.ThrowIfNull(entity);

        return new IntegrationModel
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
    /// Maps a domain <see cref="Integration"/> entity to <see cref="IntegrationDto"/> via <see cref="ToModel"/> and <see cref="ToDto"/>.
    /// </summary>
    public static IntegrationDto ToIntegrationDto(
        this Integration entity,
        SecureIdMapper? ids = null
    ) => entity.ToModel(ids).ToDto();

    /// <summary>
    /// Maps a domain <see cref="Integration"/> entity to <see cref="IntegrationResponse"/> via the compile-time <see cref="ToDto"/> pipeline.
    /// </summary>
    public static IntegrationResponse ToResponse(this Integration entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToIntegrationDto(ids);

        return new IntegrationResponse(
            dto.Id,
            dto.Name,
            dto.Description,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>
    /// Maps a domain <see cref="Integration"/> entity to <see cref="IntegrationListResponse"/> via the compile-time <see cref="ToListDto"/> pipeline.
    /// </summary>
    public static IntegrationListResponse ToListResponse(
        this Integration entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(ids);
        var dto = entity.ToModel(ids).ToListDto();

        return new IntegrationListResponse(
            dto.Id,
            dto.Name,
            dto.Description,
            dto.IsActive,
            dto.CreatedAt
        );
    }
}
