using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat Certification projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class CertificationModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Issuer { get; set; }
    public DateTime IssuedOn { get; set; }
    public DateTime? ExpiresOn { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="Certification"/> records.
/// </summary>
public sealed class CertificationDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Issuer { get; set; }

    [AstraValueConverter(typeof(CertificationMaps), nameof(CertificationMaps.IdentityDateTime))]
    public DateTime IssuedOn { get; set; }

    [AstraValueConverter(
        typeof(CertificationMaps),
        nameof(CertificationMaps.IdentityNullableDateTime)
    )]
    public DateTime? ExpiresOn { get; set; }

    [AstraValueConverter(typeof(CertificationMaps), nameof(CertificationMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(CertificationMaps),
        nameof(CertificationMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="Certification"/> records.
/// </summary>
public sealed class CertificationListDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Issuer { get; set; }

    [AstraValueConverter(typeof(CertificationMaps), nameof(CertificationMaps.IdentityDateTime))]
    public DateTime IssuedOn { get; set; }

    [AstraValueConverter(
        typeof(CertificationMaps),
        nameof(CertificationMaps.IdentityNullableDateTime)
    )]
    public DateTime? ExpiresOn { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Certification"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class CertificationMaps
{
    /// <summary>Maps a <see cref="CertificationModel"/> to a <see cref="CertificationDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial CertificationDto ToDto(this CertificationModel model);

    /// <summary>Maps a <see cref="CertificationModel"/> to a <see cref="CertificationListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial CertificationListDto ToListDto(this CertificationModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="Certification"/> entity into a flat <see cref="CertificationModel"/>.</summary>
    public static CertificationModel ToModel(this Certification entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new CertificationModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = entity.StaffMemberId,
            Name = entity.Name,
            Issuer = entity.Issuer,
            IssuedOn = entity.IssuedOn,
            ExpiresOn = entity.ExpiresOn,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="Certification"/> entity to <see cref="CertificationResponse"/> via <see cref="ToDto"/>.</summary>
    public static CertificationResponse ToResponse(this Certification entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new CertificationResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.Name,
            dto.Issuer,
            dto.IssuedOn,
            dto.ExpiresOn,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="Certification"/> entity to <see cref="CertificationListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static CertificationListResponse ToListResponse(
        this Certification entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new CertificationListResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.Name,
            dto.Issuer,
            dto.IssuedOn,
            dto.ExpiresOn
        );
    }
}
