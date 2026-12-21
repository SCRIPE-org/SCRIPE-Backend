using AstraFlow.Mapper;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Application.Mapping;

/// <summary>
/// Flat Party projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class PartyModel
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? LinkedAdminId { get; set; }
    public string? LinkedCustomerAccountId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Party"/> records.
/// </summary>
public sealed class PartyDto
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? LinkedAdminId { get; set; }
    public string? LinkedCustomerAccountId { get; set; }

    [AstraValueConverter(typeof(PartyMaps), nameof(PartyMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(PartyMaps), nameof(PartyMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Party"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class PartyMaps
{
    /// <summary>Maps a <see cref="PartyModel"/> to a <see cref="PartyDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial PartyDto ToDto(this PartyModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="Party"/> entity into a flat <see cref="PartyModel"/>.</summary>
    public static PartyModel ToModel(this Party entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new PartyModel
        {
            Id = ids.Encrypt(entity.Id),
            Type = entity.Type.ToString(),
            DisplayName = entity.DisplayName,
            LinkedAdminId = ids.Encrypt(entity.LinkedAdminId),
            LinkedCustomerAccountId = ids.Encrypt(entity.LinkedCustomerAccountId),
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="Party"/> entity to <see cref="PartyResponse"/> via <see cref="ToDto"/>.</summary>
    public static PartyResponse ToResponse(this Party entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new PartyResponse(
            dto.Id,
            dto.Type,
            dto.DisplayName,
            dto.LinkedAdminId,
            dto.LinkedCustomerAccountId,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="Party"/> entity to <see cref="PartyListResponse"/> via <see cref="ToDto"/>.</summary>
    public static PartyListResponse ToListResponse(this Party entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new PartyListResponse(
            dto.Id,
            dto.Type,
            dto.DisplayName,
            dto.LinkedAdminId,
            dto.LinkedCustomerAccountId,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }
}
