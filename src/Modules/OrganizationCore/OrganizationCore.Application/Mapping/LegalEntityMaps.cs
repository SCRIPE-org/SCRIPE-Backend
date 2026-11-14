using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Mapping;

/// <summary>
/// Flat LegalEntity projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class LegalEntityModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? RegistrationNumber { get; set; }
    public string Country { get; set; } = string.Empty;
    public string? DefaultTimeZone { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="LegalEntity"/> records.
/// </summary>
public sealed class LegalEntityDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? RegistrationNumber { get; set; }
    public string Country { get; set; } = string.Empty;
    public string? DefaultTimeZone { get; set; }

    [AstraValueConverter(typeof(LegalEntityMaps), nameof(LegalEntityMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(LegalEntityMaps), nameof(LegalEntityMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="LegalEntity"/> records.
/// </summary>
public sealed class LegalEntityListDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? RegistrationNumber { get; set; }
    public string Country { get; set; } = string.Empty;
    public string? DefaultTimeZone { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="LegalEntity"/> using AstraFlow 2.3.0 Roslyn generator.
/// </summary>
public static partial class LegalEntityMaps
{
    /// <summary>Maps a <see cref="LegalEntityModel"/> to a <see cref="LegalEntityDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial LegalEntityDto ToDto(this LegalEntityModel model);

    /// <summary>Maps a <see cref="LegalEntityModel"/> to a <see cref="LegalEntityListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial LegalEntityListDto ToListDto(this LegalEntityModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="LegalEntity"/> entity into a flat <see cref="LegalEntityModel"/>.</summary>
    public static LegalEntityModel ToModel(this LegalEntity entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new LegalEntityModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            RegistrationNumber = entity.RegistrationNumber,
            Country = entity.Country,
            DefaultTimeZone = entity.DefaultTimeZone,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="LegalEntity"/> entity to <see cref="LegalEntityResponse"/> via <see cref="ToDto"/>.</summary>
    public static LegalEntityResponse ToResponse(this LegalEntity entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new LegalEntityResponse(
            dto.Id,
            dto.Name,
            dto.RegistrationNumber,
            dto.Country,
            dto.DefaultTimeZone,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="LegalEntity"/> entity to <see cref="LegalEntityListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static LegalEntityListResponse ToListResponse(
        this LegalEntity entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new LegalEntityListResponse(
            dto.Id,
            dto.Name,
            dto.RegistrationNumber,
            dto.Country,
            dto.DefaultTimeZone
        );
    }
}
