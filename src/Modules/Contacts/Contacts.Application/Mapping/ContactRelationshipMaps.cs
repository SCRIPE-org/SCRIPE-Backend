using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Domain.Entities;

namespace Contacts.Application.Mapping;

/// <summary>
/// Flat ContactRelationship projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class ContactRelationshipModel
{
    public string Id { get; set; } = string.Empty;
    public string SourceContactId { get; set; } = string.Empty;
    public string TargetContactId { get; set; } = string.Empty;
    public string RelationshipType { get; set; } = string.Empty;
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="ContactRelationship"/> records.
/// </summary>
public sealed class ContactRelationshipDto
{
    public string Id { get; set; } = string.Empty;
    public string SourceContactId { get; set; } = string.Empty;
    public string TargetContactId { get; set; } = string.Empty;
    public string RelationshipType { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(ContactRelationshipMaps),
        nameof(ContactRelationshipMaps.IdentityDateTime)
    )]
    public DateTime ValidFrom { get; set; }

    [AstraValueConverter(
        typeof(ContactRelationshipMaps),
        nameof(ContactRelationshipMaps.IdentityNullableDateTime)
    )]
    public DateTime? ValidTo { get; set; }

    [AstraValueConverter(
        typeof(ContactRelationshipMaps),
        nameof(ContactRelationshipMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(ContactRelationshipMaps),
        nameof(ContactRelationshipMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="ContactRelationship"/> records.
/// </summary>
public sealed class ContactRelationshipListDto
{
    public string Id { get; set; } = string.Empty;
    public string SourceContactId { get; set; } = string.Empty;
    public string TargetContactId { get; set; } = string.Empty;
    public string RelationshipType { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(ContactRelationshipMaps),
        nameof(ContactRelationshipMaps.IdentityDateTime)
    )]
    public DateTime ValidFrom { get; set; }

    [AstraValueConverter(
        typeof(ContactRelationshipMaps),
        nameof(ContactRelationshipMaps.IdentityNullableDateTime)
    )]
    public DateTime? ValidTo { get; set; }

    [AstraValueConverter(
        typeof(ContactRelationshipMaps),
        nameof(ContactRelationshipMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="ContactRelationship"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class ContactRelationshipMaps
{
    /// <summary>Maps a <see cref="ContactRelationshipModel"/> to a <see cref="ContactRelationshipDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial ContactRelationshipDto ToDto(this ContactRelationshipModel model);

    /// <summary>Maps a <see cref="ContactRelationshipModel"/> to a <see cref="ContactRelationshipListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial ContactRelationshipListDto ToListDto(this ContactRelationshipModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="ContactRelationship"/> entity into a flat <see cref="ContactRelationshipModel"/>.</summary>
    public static ContactRelationshipModel ToModel(
        this ContactRelationship entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new ContactRelationshipModel
        {
            Id = ids.Encrypt(entity.Id),
            SourceContactId = ids.Encrypt(entity.SourceContactId),
            TargetContactId = ids.Encrypt(entity.TargetContactId),
            RelationshipType = entity.RelationshipType.ToString(),
            ValidFrom = entity.ValidFrom,
            ValidTo = entity.ValidTo,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="ContactRelationship"/> entity to <see cref="ContactRelationshipResponse"/> via <see cref="ToDto"/>.</summary>
    public static ContactRelationshipResponse ToResponse(
        this ContactRelationship entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new ContactRelationshipResponse(
            dto.Id,
            dto.SourceContactId,
            dto.TargetContactId,
            dto.RelationshipType,
            dto.ValidFrom,
            dto.ValidTo,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="ContactRelationship"/> entity to <see cref="ContactRelationshipListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static ContactRelationshipListResponse ToListResponse(
        this ContactRelationship entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new ContactRelationshipListResponse(
            dto.Id,
            dto.SourceContactId,
            dto.TargetContactId,
            dto.RelationshipType,
            dto.ValidFrom,
            dto.ValidTo,
            dto.CreatedAt
        );
    }
}
