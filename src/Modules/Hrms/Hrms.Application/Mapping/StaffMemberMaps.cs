using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat StaffMember projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class StaffMemberModel
{
    public string Id { get; set; } = string.Empty;
    public string? IdentityUserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? JobTitle { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="StaffMember"/> records.
/// </summary>
public sealed class StaffMemberDto
{
    public string Id { get; set; } = string.Empty;
    public string? IdentityUserId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? JobTitle { get; set; }
    public bool IsActive { get; set; }

    [AstraValueConverter(typeof(StaffMemberMaps), nameof(StaffMemberMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(StaffMemberMaps), nameof(StaffMemberMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="StaffMember"/> using AstraFlow 2.3.0 Roslyn generator.
/// </summary>
public static partial class StaffMemberMaps
{
    /// <summary>Maps a <see cref="StaffMemberModel"/> to a <see cref="StaffMemberDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial StaffMemberDto ToDto(this StaffMemberModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="StaffMember"/> entity into a flat <see cref="StaffMemberModel"/>.</summary>
    public static StaffMemberModel ToModel(this StaffMember entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new StaffMemberModel
        {
            Id = ids.Encrypt(entity.Id),
            IdentityUserId = entity.IdentityUserId.HasValue
                ? ids.Encrypt(entity.IdentityUserId.Value)
                : null,
            FirstName = entity.FirstName,
            LastName = entity.LastName,
            Email = entity.Email,
            JobTitle = entity.JobTitle,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="StaffMember"/> entity to <see cref="StaffMemberResponse"/> via <see cref="ToDto"/>.</summary>
    public static StaffMemberResponse ToResponse(this StaffMember entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new StaffMemberResponse(
            dto.Id,
            dto.IdentityUserId,
            dto.FirstName,
            dto.LastName,
            dto.Email,
            dto.JobTitle,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="StaffMember"/> entity to <see cref="StaffMemberListResponse"/> via <see cref="ToDto"/>.</summary>
    public static StaffMemberListResponse ToListResponse(
        this StaffMember entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new StaffMemberListResponse(
            dto.Id,
            dto.IdentityUserId,
            dto.FirstName,
            dto.LastName,
            dto.Email,
            dto.JobTitle,
            dto.IsActive,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }
}
