using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Mapping;

/// <summary>
/// Flat Site projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class SiteModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string BranchId { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? TimeZone { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="Site"/> records.
/// </summary>
public sealed class SiteDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string BranchId { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? TimeZone { get; set; }

    [AstraValueConverter(typeof(SiteMaps), nameof(SiteMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(SiteMaps), nameof(SiteMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="Site"/> records.
/// </summary>
public sealed class SiteListDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? TimeZone { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Site"/> using AstraFlow 2.3.0 Roslyn generator.
/// </summary>
public static partial class SiteMaps
{
    /// <summary>Maps a <see cref="SiteModel"/> to a <see cref="SiteDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial SiteDto ToDto(this SiteModel model);

    /// <summary>Maps a <see cref="SiteModel"/> to a <see cref="SiteListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial SiteListDto ToListDto(this SiteModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="Site"/> entity into a flat <see cref="SiteModel"/>.</summary>
    public static SiteModel ToModel(this Site entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new SiteModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            BranchId = ids.Encrypt(entity.BranchId),
            Address = entity.Address,
            TimeZone = entity.TimeZone,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="Site"/> entity to <see cref="SiteResponse"/> via <see cref="ToDto"/>.</summary>
    public static SiteResponse ToResponse(this Site entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new SiteResponse(
            dto.Id,
            dto.Name,
            dto.BranchId,
            dto.Address,
            dto.TimeZone,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="Site"/> entity to <see cref="SiteListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static SiteListResponse ToListResponse(this Site entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new SiteListResponse(dto.Id, dto.Name, dto.Address, dto.TimeZone);
    }
}
