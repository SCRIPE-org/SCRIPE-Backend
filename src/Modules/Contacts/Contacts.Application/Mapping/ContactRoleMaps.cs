using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Domain.Entities;

namespace Contacts.Application.Mapping;

/// <summary>
/// Flat ContactRole projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class ContactRoleModel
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
public sealed class ContactRoleDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string RoleType { get; set; } = string.Empty;

    [AstraValueConverter(typeof(ContactRoleMaps), nameof(ContactRoleMaps.IdentityDateTime))]
    public DateTime ValidFrom { get; set; }

    [AstraValueConverter(typeof(ContactRoleMaps), nameof(ContactRoleMaps.IdentityNullableDateTime))]
    public DateTime? ValidTo { get; set; }

    [AstraValueConverter(typeof(ContactRoleMaps), nameof(ContactRoleMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(ContactRoleMaps), nameof(ContactRoleMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="ContactRole"/> records.
/// </summary>
public sealed class ContactRoleListDto
{
    public string Id { get; set; } = string.Empty;
    public string ContactId { get; set; } = string.Empty;
    public string RoleType { get; set; } = string.Empty;

    [AstraValueConverter(typeof(ContactRoleMaps), nameof(ContactRoleMaps.IdentityDateTime))]
    public DateTime ValidFrom { get; set; }

    [AstraValueConverter(typeof(ContactRoleMaps), nameof(ContactRoleMaps.IdentityNullableDateTime))]
    public DateTime? ValidTo { get; set; }

    [AstraValueConverter(typeof(ContactRoleMaps), nameof(ContactRoleMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="ContactRole"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class ContactRoleMaps
{
    /// <summary>Maps a <see cref="ContactRoleModel"/> to a <see cref="ContactRoleDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial ContactRoleDto ToDto(this ContactRoleModel model);

    /// <summary>Maps a <see cref="ContactRoleModel"/> to a <see cref="ContactRoleListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial ContactRoleListDto ToListDto(this ContactRoleModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="ContactRole"/> entity into a flat <see cref="ContactRoleModel"/>.</summary>
    public static ContactRoleModel ToModel(this ContactRole entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new ContactRoleModel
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

    /// <summary>Maps a <see cref="ContactRole"/> entity to <see cref="ContactRoleResponse"/> via <see cref="ToDto"/>.</summary>
    public static ContactRoleResponse ToResponse(this ContactRole entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new ContactRoleResponse(
            dto.Id,
            dto.ContactId,
            dto.RoleType,
            dto.ValidFrom,
            dto.ValidTo,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="ContactRole"/> entity to <see cref="ContactRoleListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static ContactRoleListResponse ToListResponse(
        this ContactRole entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new ContactRoleListResponse(
            dto.Id,
            dto.ContactId,
            dto.RoleType,
            dto.ValidFrom,
            dto.ValidTo,
            dto.CreatedAt
        );
    }
}
