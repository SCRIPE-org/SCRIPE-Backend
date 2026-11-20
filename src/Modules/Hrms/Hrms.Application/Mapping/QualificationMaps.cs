using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat Qualification projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class QualificationModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Institution { get; set; }
    public DateTime? AwardedOn { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="Qualification"/> records.
/// </summary>
public sealed class QualificationDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Institution { get; set; }

    [AstraValueConverter(
        typeof(QualificationMaps),
        nameof(QualificationMaps.IdentityNullableDateTime)
    )]
    public DateTime? AwardedOn { get; set; }

    [AstraValueConverter(typeof(QualificationMaps), nameof(QualificationMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(QualificationMaps),
        nameof(QualificationMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="Qualification"/> records.
/// </summary>
public sealed class QualificationListDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Institution { get; set; }

    [AstraValueConverter(
        typeof(QualificationMaps),
        nameof(QualificationMaps.IdentityNullableDateTime)
    )]
    public DateTime? AwardedOn { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Qualification"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class QualificationMaps
{
    /// <summary>Maps a <see cref="QualificationModel"/> to a <see cref="QualificationDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial QualificationDto ToDto(this QualificationModel model);

    /// <summary>Maps a <see cref="QualificationModel"/> to a <see cref="QualificationListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial QualificationListDto ToListDto(this QualificationModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="Qualification"/> entity into a flat <see cref="QualificationModel"/>.</summary>
    public static QualificationModel ToModel(this Qualification entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new QualificationModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = entity.StaffMemberId,
            Title = entity.Title,
            Institution = entity.Institution,
            AwardedOn = entity.AwardedOn,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="Qualification"/> entity to <see cref="QualificationResponse"/> via <see cref="ToDto"/>.</summary>
    public static QualificationResponse ToResponse(this Qualification entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new QualificationResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.Title,
            dto.Institution,
            dto.AwardedOn,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="Qualification"/> entity to <see cref="QualificationListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static QualificationListResponse ToListResponse(
        this Qualification entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new QualificationListResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.Title,
            dto.Institution,
            dto.AwardedOn
        );
    }
}
