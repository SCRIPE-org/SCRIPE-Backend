using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Domain.Entities;

namespace Contacts.Application.Mapping;

/// <summary>
/// Flat PersonProfile projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class PersonProfileModel
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public DateTime? DateOfBirth { get; set; }
    public bool IsMinor { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public string? FullName { get; set; }
    public string? GivenName { get; set; }
    public string? MiddleNames { get; set; }
    public string? FamilyName { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="PersonProfile"/> records.
/// </summary>
public sealed class PersonProfileDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }

    [AstraValueConverter(
        typeof(PersonProfileMaps),
        nameof(PersonProfileMaps.IdentityNullableDateTime)
    )]
    public DateTime? DateOfBirth { get; set; }

    public bool IsMinor { get; set; }

    [AstraValueConverter(typeof(PersonProfileMaps), nameof(PersonProfileMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(PersonProfileMaps),
        nameof(PersonProfileMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    public string? FullName { get; set; }
    public string? GivenName { get; set; }
    public string? MiddleNames { get; set; }
    public string? FamilyName { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="PersonProfile"/> records.
/// </summary>
public sealed class PersonProfileListDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }

    [AstraValueConverter(
        typeof(PersonProfileMaps),
        nameof(PersonProfileMaps.IdentityNullableDateTime)
    )]
    public DateTime? DateOfBirth { get; set; }

    public bool IsMinor { get; set; }

    [AstraValueConverter(typeof(PersonProfileMaps), nameof(PersonProfileMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    public string? FullName { get; set; }
    public string? GivenName { get; set; }
    public string? MiddleNames { get; set; }
    public string? FamilyName { get; set; }

    [AstraValueConverter(
        typeof(PersonProfileMaps),
        nameof(PersonProfileMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="PersonProfile"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class PersonProfileMaps
{
    /// <summary>Maps a <see cref="PersonProfileModel"/> to a <see cref="PersonProfileDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial PersonProfileDto ToDto(this PersonProfileModel model);

    /// <summary>Maps a <see cref="PersonProfileModel"/> to a <see cref="PersonProfileListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial PersonProfileListDto ToListDto(this PersonProfileModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="PersonProfile"/> entity into a flat <see cref="PersonProfileModel"/>.</summary>
    public static PersonProfileModel ToModel(this PersonProfile entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        var encryptedContactId = ids.Encrypt(entity.ContactId);

        return new PersonProfileModel
        {
            Id = ids.Encrypt(entity.Id),
            ContactId = encryptedContactId,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            DateOfBirth = entity.DateOfBirth,
            IsMinor = entity.IsMinor,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            FullName = entity.FullName,
            GivenName = entity.GivenName,
            MiddleNames = entity.MiddleNames,
            FamilyName = entity.FamilyName,
        };
    }

    /// <summary>Maps a <see cref="PersonProfile"/> entity to <see cref="PersonProfileResponse"/> via <see cref="ToDto"/>.</summary>
    public static PersonProfileResponse ToResponse(this PersonProfile entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new PersonProfileResponse(
            dto.Id,
            dto.ContactId,
            dto.FirstName,
            dto.LastName,
            dto.DateOfBirth,
            dto.IsMinor,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.FullName,
            dto.GivenName,
            dto.MiddleNames,
            dto.FamilyName
        );
    }

    /// <summary>Maps a <see cref="PersonProfile"/> entity to <see cref="PersonProfileListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static PersonProfileListResponse ToListResponse(
        this PersonProfile entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new PersonProfileListResponse(
            dto.Id,
            dto.ContactId,
            dto.FirstName,
            dto.LastName,
            dto.DateOfBirth,
            dto.IsMinor,
            dto.CreatedAt,
            dto.FullName,
            dto.GivenName,
            dto.MiddleNames,
            dto.FamilyName,
            dto.ModifiedAt
        );
    }
}
