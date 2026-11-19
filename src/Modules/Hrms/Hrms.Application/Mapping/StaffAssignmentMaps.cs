using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat StaffAssignment projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class StaffAssignmentModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string OrganizationUnitId { get; set; } = string.Empty;
    public string AssignmentType { get; set; } = string.Empty;
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="StaffAssignment"/> records.
/// </summary>
public sealed class StaffAssignmentDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string OrganizationUnitId { get; set; } = string.Empty;
    public string AssignmentType { get; set; } = string.Empty;

    [AstraValueConverter(typeof(StaffAssignmentMaps), nameof(StaffAssignmentMaps.IdentityDateTime))]
    public DateTime ValidFrom { get; set; }

    [AstraValueConverter(
        typeof(StaffAssignmentMaps),
        nameof(StaffAssignmentMaps.IdentityNullableDateTime)
    )]
    public DateTime? ValidTo { get; set; }

    [AstraValueConverter(typeof(StaffAssignmentMaps), nameof(StaffAssignmentMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(StaffAssignmentMaps),
        nameof(StaffAssignmentMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="StaffAssignment"/> records.
/// </summary>
public sealed class StaffAssignmentListDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string OrganizationUnitId { get; set; } = string.Empty;
    public string AssignmentType { get; set; } = string.Empty;

    [AstraValueConverter(typeof(StaffAssignmentMaps), nameof(StaffAssignmentMaps.IdentityDateTime))]
    public DateTime ValidFrom { get; set; }

    [AstraValueConverter(
        typeof(StaffAssignmentMaps),
        nameof(StaffAssignmentMaps.IdentityNullableDateTime)
    )]
    public DateTime? ValidTo { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="StaffAssignment"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class StaffAssignmentMaps
{
    /// <summary>Maps a <see cref="StaffAssignmentModel"/> to a <see cref="StaffAssignmentDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial StaffAssignmentDto ToDto(this StaffAssignmentModel model);

    /// <summary>Maps a <see cref="StaffAssignmentModel"/> to a <see cref="StaffAssignmentListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial StaffAssignmentListDto ToListDto(this StaffAssignmentModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="StaffAssignment"/> entity into a flat <see cref="StaffAssignmentModel"/>.</summary>
    public static StaffAssignmentModel ToModel(this StaffAssignment entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new StaffAssignmentModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = entity.StaffMemberId,
            OrganizationUnitId = entity.OrganizationUnitId,
            AssignmentType = entity.AssignmentType,
            ValidFrom = entity.ValidFrom,
            ValidTo = entity.ValidTo,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="StaffAssignment"/> entity to <see cref="StaffAssignmentResponse"/> via <see cref="ToDto"/>.</summary>
    public static StaffAssignmentResponse ToResponse(
        this StaffAssignment entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new StaffAssignmentResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.OrganizationUnitId,
            dto.AssignmentType,
            dto.ValidFrom,
            dto.ValidTo,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps a <see cref="StaffAssignment"/> entity to <see cref="StaffAssignmentListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static StaffAssignmentListResponse ToListResponse(
        this StaffAssignment entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new StaffAssignmentListResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.OrganizationUnitId,
            dto.AssignmentType,
            dto.ValidFrom,
            dto.ValidTo
        );
    }
}
