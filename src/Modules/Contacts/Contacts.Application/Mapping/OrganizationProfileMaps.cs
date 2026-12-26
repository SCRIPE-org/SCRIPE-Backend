using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Domain.Entities;

namespace Contacts.Application.Mapping;

/// <summary>
/// Flat OrganizationProfile projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class OrganizationProfileModel
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    public string? TaxId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="OrganizationProfile"/> records.
/// </summary>
public sealed class OrganizationProfileDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    public string? TaxId { get; set; }

    [AstraValueConverter(
        typeof(OrganizationProfileMaps),
        nameof(OrganizationProfileMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(OrganizationProfileMaps),
        nameof(OrganizationProfileMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="OrganizationProfile"/> records.
/// </summary>
public sealed class OrganizationProfileListDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string LegalName { get; set; } = string.Empty;
    public string? TaxId { get; set; }

    [AstraValueConverter(
        typeof(OrganizationProfileMaps),
        nameof(OrganizationProfileMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="OrganizationProfile"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class OrganizationProfileMaps
{
    /// <summary>Maps a <see cref="OrganizationProfileModel"/> to a <see cref="OrganizationProfileDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial OrganizationProfileDto ToDto(this OrganizationProfileModel model);

    /// <summary>Maps a <see cref="OrganizationProfileModel"/> to a <see cref="OrganizationProfileListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial OrganizationProfileListDto ToListDto(this OrganizationProfileModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="OrganizationProfile"/> entity into a flat <see cref="OrganizationProfileModel"/>.</summary>
    public static OrganizationProfileModel ToModel(
        this OrganizationProfile entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new OrganizationProfileModel
        {
            Id = ids.Encrypt(entity.Id),
            ContactId = ids.Encrypt(entity.ContactId),
            LegalName = entity.LegalName,
            TaxId = entity.TaxId,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="OrganizationProfile"/> entity to <see cref="OrganizationProfileResponse"/> via <see cref="ToDto"/>.</summary>
    public static OrganizationProfileResponse ToResponse(
        this OrganizationProfile entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new OrganizationProfileResponse(
            dto.Id,
            dto.ContactId,
            dto.LegalName,
            dto.TaxId,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="OrganizationProfile"/> entity to <see cref="OrganizationProfileListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static OrganizationProfileListResponse ToListResponse(
        this OrganizationProfile entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new OrganizationProfileListResponse(
            dto.Id,
            dto.ContactId,
            dto.LegalName,
            dto.TaxId,
            dto.CreatedAt
        );
    }
}
