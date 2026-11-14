using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Mapping;

/// <summary>
/// Flat Branch projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class BranchModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string BusinessUnitId { get; set; } = string.Empty;
    public string? TimeZone { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="Branch"/> records.
/// </summary>
public sealed class BranchDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string BusinessUnitId { get; set; } = string.Empty;
    public string? TimeZone { get; set; }

    [AstraValueConverter(typeof(BranchMaps), nameof(BranchMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(BranchMaps), nameof(BranchMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="Branch"/> records.
/// </summary>
public sealed class BranchListDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? TimeZone { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Branch"/> using AstraFlow 2.3.0 Roslyn generator.
/// </summary>
public static partial class BranchMaps
{
    /// <summary>Maps a <see cref="BranchModel"/> to a <see cref="BranchDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial BranchDto ToDto(this BranchModel model);

    /// <summary>Maps a <see cref="BranchModel"/> to a <see cref="BranchListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial BranchListDto ToListDto(this BranchModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="Branch"/> entity into a flat <see cref="BranchModel"/>.</summary>
    public static BranchModel ToModel(this Branch entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new BranchModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            BusinessUnitId = ids.Encrypt(entity.BusinessUnitId),
            TimeZone = entity.TimeZone,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="Branch"/> entity to <see cref="BranchResponse"/> via <see cref="ToDto"/>.</summary>
    public static BranchResponse ToResponse(this Branch entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new BranchResponse(
            dto.Id,
            dto.Name,
            dto.BusinessUnitId,
            dto.TimeZone,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="Branch"/> entity to <see cref="BranchListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static BranchListResponse ToListResponse(this Branch entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new BranchListResponse(dto.Id, dto.Name, dto.TimeZone);
    }
}
