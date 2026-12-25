using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Domain.Entities;

namespace Contacts.Application.Mapping;

/// <summary>
/// Flat ContactPoint projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class ContactPointModel
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? Value { get; set; }
    public bool IsPrimary { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="ContactPoint"/> records.
/// </summary>
public sealed class ContactPointDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? Value { get; set; }
    public bool IsPrimary { get; set; }

    [AstraValueConverter(typeof(ContactPointMaps), nameof(ContactPointMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(ContactPointMaps),
        nameof(ContactPointMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="ContactPoint"/> records.
/// </summary>
public sealed class ContactPointListDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? Value { get; set; }
    public bool IsPrimary { get; set; }

    [AstraValueConverter(typeof(ContactPointMaps), nameof(ContactPointMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="ContactPoint"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class ContactPointMaps
{
    /// <summary>Maps a <see cref="ContactPointModel"/> to a <see cref="ContactPointDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial ContactPointDto ToDto(this ContactPointModel model);

    /// <summary>Maps a <see cref="ContactPointModel"/> to a <see cref="ContactPointListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial ContactPointListDto ToListDto(this ContactPointModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="ContactPoint"/> entity into a flat <see cref="ContactPointModel"/>.</summary>
    public static ContactPointModel ToModel(this ContactPoint entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new ContactPointModel
        {
            Id = ids.Encrypt(entity.Id),
            ContactId = ids.Encrypt(entity.ContactId),
            Type = entity.Type.ToString(),
            Value = entity.Value,
            IsPrimary = entity.IsPrimary,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="ContactPoint"/> entity to <see cref="ContactPointResponse"/> via <see cref="ToDto"/>.</summary>
    public static ContactPointResponse ToResponse(this ContactPoint entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new ContactPointResponse(
            dto.Id,
            dto.ContactId,
            dto.Type,
            dto.Value,
            dto.IsPrimary,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="ContactPoint"/> entity to <see cref="ContactPointListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static ContactPointListResponse ToListResponse(
        this ContactPoint entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new ContactPointListResponse(
            dto.Id,
            dto.ContactId,
            dto.Type,
            dto.Value,
            dto.IsPrimary,
            dto.CreatedAt
        );
    }
}
