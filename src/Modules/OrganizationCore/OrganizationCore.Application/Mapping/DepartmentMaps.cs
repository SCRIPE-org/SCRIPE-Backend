using AstraFlow.Mapper;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Mapping;

/// <summary>
/// Flat Department projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class DepartmentModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string BranchId { get; set; } = string.Empty;
    public string? BranchName { get; set; }
    public string? ParentDepartmentId { get; set; }
    public string? ParentDepartmentName { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated detail DTO projection for <see cref="Department"/> records.
/// </summary>
public sealed class DepartmentDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string BranchId { get; set; } = string.Empty;
    public string? BranchName { get; set; }
    public string? ParentDepartmentId { get; set; }
    public string? ParentDepartmentName { get; set; }
    public bool IsActive { get; set; }
    public string? Description { get; set; }

    [AstraValueConverter(typeof(DepartmentMaps), nameof(DepartmentMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(DepartmentMaps), nameof(DepartmentMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated list DTO projection for <see cref="Department"/> records.
/// </summary>
public sealed class DepartmentListDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string BranchId { get; set; } = string.Empty;
    public string? BranchName { get; set; }
    public string? ParentDepartmentId { get; set; }
    public string? ParentDepartmentName { get; set; }
    public bool IsActive { get; set; }
    public string? Description { get; set; }

    [AstraValueConverter(typeof(DepartmentMaps), nameof(DepartmentMaps.ToNullableDateTime))]
    public DateTime? CreatedAt { get; set; }

    [AstraValueConverter(typeof(DepartmentMaps), nameof(DepartmentMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="Department"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class DepartmentMaps
{
    /// <summary>Maps a <see cref="DepartmentModel"/> to a <see cref="DepartmentDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial DepartmentDto ToDto(this DepartmentModel model);

    /// <summary>Maps a <see cref="DepartmentModel"/> to a <see cref="DepartmentListDto"/> at compile time.</summary>
    [AstraGenerateMapping]
    public static partial DepartmentListDto ToListDto(this DepartmentModel model);

    /// <summary>Identity converter for <see cref="DateTime"/>.</summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>Identity converter for nullable <see cref="DateTime"/>.</summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>Converts <see cref="DateTime"/> to nullable <see cref="DateTime"/>.</summary>
    public static DateTime? ToNullableDateTime(DateTime value) => value;

    /// <summary>Converts a domain <see cref="Department"/> entity into a flat <see cref="DepartmentModel"/>.</summary>
    public static DepartmentModel ToModel(this Department entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new DepartmentModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            Code = entity.Code,
            NameEn = entity.NameEn,
            NameAr = entity.NameAr,
            BranchId = ids.Encrypt(entity.BranchId),
            BranchName = entity.BranchNavigation?.Name,
            ParentDepartmentId = entity.ParentDepartmentId.HasValue
                ? ids.Encrypt(entity.ParentDepartmentId.Value)
                : null,
            ParentDepartmentName = entity.ParentDepartmentNavigation?.Name,
            IsActive = entity.IsActive,
            Description = entity.Description,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
        };
    }

    /// <summary>Maps a <see cref="Department"/> entity to <see cref="DepartmentResponse"/> via <see cref="ToDto"/>.</summary>
    public static DepartmentResponse ToResponse(this Department entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToDto();
        return new DepartmentResponse(
            dto.Id,
            dto.Name,
            dto.BranchId,
            dto.ParentDepartmentId,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.Code,
            dto.NameEn,
            dto.NameAr,
            dto.BranchName,
            dto.ParentDepartmentName,
            dto.IsActive,
            dto.Description
        );
    }

    /// <summary>Maps a <see cref="Department"/> entity to <see cref="DepartmentListResponse"/> via <see cref="ToListDto"/>.</summary>
    public static DepartmentListResponse ToListResponse(this Department entity, SecureIdMapper ids)
    {
        var dto = entity.ToModel(ids).ToListDto();
        return new DepartmentListResponse(
            dto.Id,
            dto.Name,
            dto.Code,
            dto.NameEn,
            dto.NameAr,
            dto.BranchId,
            dto.BranchName,
            dto.ParentDepartmentId,
            dto.ParentDepartmentName,
            dto.IsActive,
            dto.Description,
            dto.CreatedAt,
            dto.ModifiedAt
        );
    }
}
