using AstraFlow.Mapper;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;

namespace Hrms.Application.Mapping;

/// <summary>
/// Flat EmploymentRecord projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class EmploymentRecordModel
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string EmploymentType { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="EmploymentRecord"/> records.
/// </summary>
public sealed class EmploymentRecordDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string EmploymentType { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(EmploymentRecordMaps),
        nameof(EmploymentRecordMaps.IdentityDateTime)
    )]
    public DateTime StartDate { get; set; }

    [AstraValueConverter(
        typeof(EmploymentRecordMaps),
        nameof(EmploymentRecordMaps.IdentityNullableDateTime)
    )]
    public DateTime? EndDate { get; set; }

    [AstraValueConverter(
        typeof(EmploymentRecordMaps),
        nameof(EmploymentRecordMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(EmploymentRecordMaps),
        nameof(EmploymentRecordMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="EmploymentRecord"/> records.
/// </summary>
public sealed class EmploymentRecordListDto
{
    public string Id { get; set; } = string.Empty;
    public string StaffMemberId { get; set; } = string.Empty;
    public string EmploymentType { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(EmploymentRecordMaps),
        nameof(EmploymentRecordMaps.IdentityDateTime)
    )]
    public DateTime StartDate { get; set; }

    [AstraValueConverter(
        typeof(EmploymentRecordMaps),
        nameof(EmploymentRecordMaps.IdentityNullableDateTime)
    )]
    public DateTime? EndDate { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="EmploymentRecord"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class EmploymentRecordMaps
{
    /// <summary>Maps an <see cref="EmploymentRecordModel"/> to an <see cref="EmploymentRecordDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial EmploymentRecordDto ToDto(this EmploymentRecordModel model);

    /// <summary>Maps an <see cref="EmploymentRecordModel"/> to an <see cref="EmploymentRecordListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial EmploymentRecordListDto ToListDto(this EmploymentRecordModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts a domain <see cref="EmploymentRecord"/> entity into a flat <see cref="EmploymentRecordModel"/>.</summary>
    public static EmploymentRecordModel ToModel(this EmploymentRecord entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new EmploymentRecordModel
        {
            Id = ids.Encrypt(entity.Id),
            StaffMemberId = entity.StaffMemberId,
            EmploymentType = entity.EmploymentType,
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps an <see cref="EmploymentRecord"/> entity to <see cref="EmploymentRecordResponse"/> via <see cref="ToDto"/>.</summary>
    public static EmploymentRecordResponse ToResponse(
        this EmploymentRecord entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new EmploymentRecordResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.EmploymentType,
            dto.StartDate,
            dto.EndDate,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }

    /// <summary>Maps an <see cref="EmploymentRecord"/> entity to <see cref="EmploymentRecordListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static EmploymentRecordListResponse ToListResponse(
        this EmploymentRecord entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new EmploymentRecordListResponse(
            dto.Id,
            dto.StaffMemberId,
            dto.EmploymentType,
            dto.StartDate,
            dto.EndDate
        );
    }
}
