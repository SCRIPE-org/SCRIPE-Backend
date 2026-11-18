using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Mapping;

/// <summary>
/// Flat Team projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class TeamModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DepartmentId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="Team"/> records.
/// </summary>
public sealed class TeamDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DepartmentId { get; set; } = string.Empty;

    [AstraValueConverter(typeof(TeamMaps), nameof(TeamMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(TeamMaps), nameof(TeamMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="Team"/> records.
/// </summary>
public sealed class TeamListDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Team"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class TeamMaps
{
    /// <summary>Maps a <see cref="TeamModel"/> to a <see cref="TeamDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial TeamDto ToDto(this TeamModel model);

    /// <summary>Maps a <see cref="TeamModel"/> to a <see cref="TeamListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial TeamListDto ToListDto(this TeamModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="Team"/> entity into a flat <see cref="TeamModel"/>.</summary>
    public static TeamModel ToModel(this Team entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new TeamModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            DepartmentId = ids.Encrypt(entity.DepartmentId),
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="Team"/> entity to <see cref="TeamResponse"/> via <see cref="ToDto"/>.</summary>
    public static TeamResponse ToResponse(this Team entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new TeamResponse(
            dto.Id,
            dto.Name,
            dto.DepartmentId,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="Team"/> entity to <see cref="TeamListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static TeamListResponse ToListResponse(this Team entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new TeamListResponse(dto.Id, dto.Name);
    }
}
