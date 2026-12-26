using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Domain.Entities;

namespace Contacts.Application.Mapping;

/// <summary>
/// Flat ContactRole projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class PartyRoleModel
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string RoleType { get; set; } = string.Empty;
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="ContactRole"/> records.
/// </summary>
public sealed class PartyRoleDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string RoleType { get; set; } = string.Empty;

    [AstraValueConverter(typeof(PartyRoleMaps), nameof(PartyRoleMaps.IdentityDateTime))]
    public DateTime ValidFrom { get; set; }

    [AstraValueConverter(typeof(PartyRoleMaps), nameof(PartyRoleMaps.IdentityNullableDateTime))]
    public DateTime? ValidTo { get; set; }

    [AstraValueConverter(typeof(PartyRoleMaps), nameof(PartyRoleMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(PartyRoleMaps), nameof(PartyRoleMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="ContactRole"/> records.
/// </summary>
public sealed class PartyRoleListDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string RoleType { get; set; } = string.Empty;

    [AstraValueConverter(typeof(PartyRoleMaps), nameof(PartyRoleMaps.IdentityDateTime))]
    public DateTime ValidFrom { get; set; }

    [AstraValueConverter(typeof(PartyRoleMaps), nameof(PartyRoleMaps.IdentityNullableDateTime))]
    public DateTime? ValidTo { get; set; }

    [AstraValueConverter(typeof(PartyRoleMaps), nameof(PartyRoleMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="ContactRole"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class PartyRoleMaps
{
    /// <summary>Maps a <see cref="PartyRoleModel"/> to a <see cref="PartyRoleDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial PartyRoleDto ToDto(this PartyRoleModel model);

    /// <summary>Maps a <see cref="PartyRoleModel"/> to a <see cref="PartyRoleListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial PartyRoleListDto ToListDto(this PartyRoleModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="ContactRole"/> entity into a flat <see cref="PartyRoleModel"/>.</summary>
    public static PartyRoleModel ToModel(this ContactRole entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new PartyRoleModel
        {
            Id = ids.Encrypt(entity.Id),
            ContactId = ids.Encrypt(entity.ContactId),
            RoleType = entity.RoleType.ToString(),
            ValidFrom = entity.ValidFrom,
            ValidTo = entity.ValidTo,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="ContactRole"/> entity to <see cref="PartyRoleResponse"/> via <see cref="ToDto"/>.</summary>
    public static PartyRoleResponse ToResponse(this ContactRole entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new PartyRoleResponse(
            dto.Id,
            dto.ContactId,
            dto.RoleType,
            dto.ValidFrom,
            dto.ValidTo,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="ContactRole"/> entity to <see cref="PartyRoleListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static PartyRoleListResponse ToListResponse(this ContactRole entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new PartyRoleListResponse(
            dto.Id,
            dto.ContactId,
            dto.RoleType,
            dto.ValidFrom,
            dto.ValidTo,
            dto.CreatedAt
        );
    }
}
