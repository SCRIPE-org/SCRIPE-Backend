using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat StaffCompetency projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class StaffCompetencyModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string CompetencyName { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="StaffCompetency"/> records.
/// </summary>
public sealed class StaffCompetencyDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string CompetencyName { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;

    [AstraValueConverter(typeof(StaffCompetencyMaps), nameof(StaffCompetencyMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(StaffCompetencyMaps),
        nameof(StaffCompetencyMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="StaffCompetency"/> records.
/// </summary>
public sealed class StaffCompetencyListDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string CompetencyName { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="StaffCompetency"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class StaffCompetencyMaps
{
    /// <summary>Maps a <see cref="StaffCompetencyModel"/> to a <see cref="StaffCompetencyDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial StaffCompetencyDto ToDto(this StaffCompetencyModel model);

    /// <summary>Maps a <see cref="StaffCompetencyModel"/> to a <see cref="StaffCompetencyListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial StaffCompetencyListDto ToListDto(this StaffCompetencyModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="StaffCompetency"/> entity into a flat <see cref="StaffCompetencyModel"/>.</summary>
    public static StaffCompetencyModel ToModel(this StaffCompetency entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new StaffCompetencyModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = entity.StaffMemberId,
            CompetencyName = entity.CompetencyName,
            Level = entity.Level,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="StaffCompetency"/> entity to <see cref="StaffCompetencyResponse"/> via <see cref="ToDto"/>.</summary>
    public static StaffCompetencyResponse ToResponse(
        this StaffCompetency entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new StaffCompetencyResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.CompetencyName,
            dto.Level,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="StaffCompetency"/> entity to <see cref="StaffCompetencyListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static StaffCompetencyListResponse ToListResponse(
        this StaffCompetency entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new StaffCompetencyListResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.CompetencyName,
            dto.Level
        );
    }
}
