using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat JobDefinition projection model for compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class JobDefinitionModel
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="JobDefinition"/>.
/// </summary>
public sealed class JobDefinitionDto
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(JobDefinitionMaps), nameof(JobDefinitionMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(JobDefinitionMaps),
        nameof(JobDefinitionMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="JobDefinition"/>.
/// </summary>
public sealed class JobDefinitionListDto
{
    public string Id { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(JobDefinitionMaps), nameof(JobDefinitionMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="JobDefinition"/>.
/// </summary>
public static partial class JobDefinitionMaps
{
    [AstraGenerateMapping]
    public static partial JobDefinitionDto ToDto(this JobDefinitionModel model);

    [AstraGenerateMapping]
    public static partial JobDefinitionListDto ToListDto(this JobDefinitionModel model);

    public static DateTime IdentityDateTime(DateTime value) => value;

    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    public static JobDefinitionModel ToModel(this JobDefinition entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new JobDefinitionModel
        {
            Id = ids.Encrypt(entity.Id),
            Code = entity.Code,
            Title = entity.Title,
            Description = entity.Description,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    public static JobDefinitionResponse ToResponse(this JobDefinition entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new JobDefinitionResponse(
            dto.Id,
            dto.Code,
            dto.Title,
            dto.Description,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    public static JobDefinitionListResponse ToListResponse(
        this JobDefinition entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new JobDefinitionListResponse(
            dto.Id,
            dto.Code,
            dto.Title,
            dto.Description,
            dto.IsActive,
            dto.CreatedAt
        );
    }
}
