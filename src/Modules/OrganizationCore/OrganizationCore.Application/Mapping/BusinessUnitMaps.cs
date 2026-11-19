using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Mapping;

/// <summary>
/// Flat BusinessUnit projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class BusinessUnitModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string LegalEntityId { get; set; } = string.Empty;
    public string? ParentBusinessUnitId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="BusinessUnit"/> records.
/// </summary>
public sealed class BusinessUnitDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string LegalEntityId { get; set; } = string.Empty;
    public string? ParentBusinessUnitId { get; set; }

    [AstraValueConverter(typeof(BusinessUnitMaps), nameof(BusinessUnitMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(BusinessUnitMaps),
        nameof(BusinessUnitMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="BusinessUnit"/> records.
/// </summary>
public sealed class BusinessUnitListDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="BusinessUnit"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class BusinessUnitMaps
{
    /// <summary>Maps a <see cref="BusinessUnitModel"/> to a <see cref="BusinessUnitDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial BusinessUnitDto ToDto(this BusinessUnitModel model);

    /// <summary>Maps a <see cref="BusinessUnitModel"/> to a <see cref="BusinessUnitListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial BusinessUnitListDto ToListDto(this BusinessUnitModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="BusinessUnit"/> entity into a flat <see cref="BusinessUnitModel"/>.</summary>
    public static BusinessUnitModel ToModel(this BusinessUnit entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new BusinessUnitModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            LegalEntityId = ids.Encrypt(entity.LegalEntityId),
            ParentBusinessUnitId = entity.ParentBusinessUnitId.HasValue
                ? ids.Encrypt(entity.ParentBusinessUnitId.Value)
                : null,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="BusinessUnit"/> entity to <see cref="BusinessUnitResponse"/> via <see cref="ToDto"/>.</summary>
    public static BusinessUnitResponse ToResponse(this BusinessUnit entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new BusinessUnitResponse(
            dto.Id,
            dto.Name,
            dto.LegalEntityId,
            dto.ParentBusinessUnitId,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="BusinessUnit"/> entity to <see cref="BusinessUnitListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static BusinessUnitListResponse ToListResponse(
        this BusinessUnit entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new BusinessUnitListResponse(dto.Id, dto.Name);
    }
}
