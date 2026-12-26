using AstraFlow.Mapper;
using Contacts.Application.DTOs;
using Contacts.Domain.Entities;

namespace Contacts.Application.Mapping;

/// <summary>
/// Flat Contact projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class ContactModel
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? LinkedUserId { get; set; }
    public string? LinkedCustomerAccountId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Contact"/> records.
/// </summary>
public sealed class ContactDto
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? LinkedUserId { get; set; }
    public string? LinkedCustomerAccountId { get; set; }

    [AstraValueConverter(typeof(ContactMaps), nameof(ContactMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(ContactMaps), nameof(ContactMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Contact"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class ContactMaps
{
    /// <summary>Maps a <see cref="ContactModel"/> to a <see cref="ContactDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial ContactDto ToDto(this ContactModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="Contact"/> entity into a flat <see cref="ContactModel"/>.</summary>
    public static ContactModel ToModel(this Contact entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new ContactModel
        {
            Id = ids.Encrypt(entity.Id),
            Type = entity.Type.ToString(),
            DisplayName = entity.DisplayName,
            LinkedUserId = ids.Encrypt(entity.LinkedUserId),
            LinkedCustomerAccountId = ids.Encrypt(entity.LinkedCustomerAccountId),
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="Contact"/> entity to <see cref="ContactResponse"/> via <see cref="ToDto"/>.</summary>
    public static ContactResponse ToResponse(this Contact entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new ContactResponse(
            dto.Id,
            dto.Type,
            dto.DisplayName,
            dto.LinkedUserId,
            dto.LinkedCustomerAccountId,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="Contact"/> entity to <see cref="ContactListResponse"/> via <see cref="ToDto"/>.</summary>
    public static ContactListResponse ToListResponse(this Contact entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new ContactListResponse(
            dto.Id,
            dto.Type,
            dto.DisplayName,
            dto.LinkedUserId,
            dto.LinkedCustomerAccountId,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }
}
